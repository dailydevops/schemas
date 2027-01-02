namespace NetEvolve.Schemas.Testing.IO;

using System;
using System.IO;
using System.Threading;

/// <summary>A uniquely named folder in the temp directory that is removed again when it is disposed.</summary>
/// <remarks>
/// The name is registered before the folder is created, so a failure halfway through the setup still leaves nothing
/// behind once the owner is disposed. Removal never follows a link or junction out of the folder.
/// </remarks>
public sealed class TemporaryFolder : IDisposable
{
    private const int Attempts = 5;

    /// <summary>Initializes a new instance of the <see cref="TemporaryFolder"/> class and creates the folder.</summary>
    /// <param name="prefix">The prefix of the folder name.</param>
    public TemporaryFolder(string prefix)
    {
        ArgumentException.ThrowIfNullOrEmpty(prefix);
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{prefix}-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(Path);
    }

    /// <summary>Gets the full path of the folder.</summary>
    public string Path { get; }

    /// <summary>Combines the path of the folder with the given segments.</summary>
    /// <param name="segments">The segments to append.</param>
    /// <returns>The combined path.</returns>
    public string Combine(params string[] segments) => System.IO.Path.Combine([Path, .. segments]);

    /// <inheritdoc />
    public void Dispose() => Delete(Path);

    /// <summary>Removes a folder with everything in it, or a single file, and does nothing when it does not exist.</summary>
    /// <remarks>
    /// A link or junction inside the folder is removed itself; its target is neither entered nor touched. A folder
    /// that is still locked is retried a few times before the failure is raised.
    /// </remarks>
    /// <param name="path">The folder or file to remove.</param>
    public static void Delete(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                DeleteOnce(path);
                return;
            }
            catch (Exception e) when (attempt < Attempts && e is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(50 * attempt);
            }
        }
    }

    private static void DeleteOnce(string path)
    {
        if (File.Exists(path))
        {
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
            return;
        }

        var info = new DirectoryInfo(path);
        if (!info.Exists)
        {
            return;
        }

        if (info.LinkTarget is not null || info.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            // Deleting without recursion removes the link and leaves its target alone.
            info.Delete(recursive: false);
            return;
        }

        // Windows does not remove a read-only directory.
        info.Attributes &= ~FileAttributes.ReadOnly;
        foreach (var entry in info.EnumerateFileSystemInfos())
        {
            if (entry is DirectoryInfo directory)
            {
                DeleteOnce(directory.FullName);
            }
            else
            {
                entry.Attributes = FileAttributes.Normal;
                entry.Delete();
            }
        }

        info.Delete(recursive: false);
    }
}
