namespace NetEvolve.Schemas.Schematron;

using System;
using System.IO;
using System.Threading;

/// <summary>Writes result documents below one root directory and refuses everything else.</summary>
/// <remarks>
/// <para>
/// Missing directories are created. Every symbolic link, junction, or other reparse point below the root is refused, so a write
/// never leaves the root through one. Windows device names, trailing dots or spaces, and the characters <c>&lt; &gt; " | *</c> are
/// refused on every platform. The content goes to a temporary file in the target directory, which is then renamed; an existing file
/// is not overwritten unless the constructor allows it.
/// </para>
/// <para>
/// Limitations: the file system can change between the check and the write (time of check to time of use), so the root directory
/// must not be writable by untrusted parties; the root directory itself is trusted and never checked for links.
/// </para>
/// </remarks>
public sealed class SandboxedFileSystemResultDocumentWriter : ISchematronResultDocumentWriter
{
    private readonly string _root;
    private readonly bool _allowOverwrite;

    /// <summary>Initializes a new instance of the <see cref="SandboxedFileSystemResultDocumentWriter"/> class.</summary>
    /// <param name="rootDirectory">The root directory; a relative path is resolved against the current directory once.</param>
    /// <param name="allowOverwrite"><see langword="true"/> to replace an existing file.</param>
    public SandboxedFileSystemResultDocumentWriter(string rootDirectory, bool allowOverwrite = false)
    {
        ArgumentNullException.ThrowIfNullOrWhiteSpace(rootDirectory);

        _root = Path.GetFullPath(rootDirectory);
        _allowOverwrite = allowOverwrite;
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException"><paramref name="document"/> is the default value.</exception>
    /// <exception cref="IOException">The path is refused, or the file cannot be written.</exception>
    public void Write(in SchematronResultDocument document, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNullOrEmpty(document.RelativePath, nameof(document));

        var segments = document.RelativePath.Split('/');
        foreach (var segment in segments)
        {
            if (!IsPortableName(segment))
            {
                throw Refused(document.RelativePath, "a name is not portable");
            }
        }

        var directory = _root;
        _ = Directory.CreateDirectory(directory);
        for (var i = 0; i < segments.Length - 1; i++)
        {
            directory = Path.Combine(directory, segments[i]);
            var found = AttributesOf(directory);
            if (found is null)
            {
                _ = Directory.CreateDirectory(directory);
                found = AttributesOf(directory);
            }

            if (found is not { } attributes || !IsPlain(attributes, directory: true))
            {
                throw Refused(document.RelativePath, "a parent is a link or a file");
            }
        }

        var target = Path.Combine(directory, segments[segments.Length - 1]);
        var existing = AttributesOf(target);
        if (existing is { } current && !IsPlain(current, directory: false))
        {
            throw Refused(document.RelativePath, "the target is a link or a directory");
        }

        if (existing is not null && !_allowOverwrite)
        {
            throw Refused(document.RelativePath, "the file exists");
        }

        var temporary = Path.Combine(directory, "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var bytes = document.Content.ToArray();
                stream.Write(bytes, 0, bytes.Length);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (existing is null)
            {
                // Move fails when the target appeared in the meantime, so nothing is overwritten by accident.
                File.Move(temporary, target);
            }
            else
            {
                File.Replace(temporary, target, null);
            }
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    // The attributes of the entry itself, without following a link; null when there is no entry.
    private static FileAttributes? AttributesOf(string path)
    {
        try
        {
            return File.GetAttributes(path);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static bool IsPlain(FileAttributes attributes, bool directory) =>
        (attributes & FileAttributes.ReparsePoint) == 0 && ((attributes & FileAttributes.Directory) != 0) == directory;

    private static bool IsPortableName(string name)
    {
        if (name[name.Length - 1] is '.' or ' ' || name.AsSpan().IndexOfAny("<>\"|*".AsSpan()) >= 0)
        {
            return false;
        }

        var dot = name.AsSpan().IndexOf('.');
        var stem = (dot < 0 ? name : name.Substring(0, dot)).TrimEnd(' ').ToUpperInvariant();
        return stem is not ("CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$")
            && !(
                stem.Length == 4
                && (
                    stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)
                )
                && stem[3] is (>= '0' and <= '9') or '¹' or '²' or '³'
            );
    }

    private static IOException Refused(string path, string reason) =>
        new($"The result document '{path}' was not written: {reason}.");
}
