namespace NetEvolve.Schemas.XPath.Context;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;

/// <summary>
/// The opt-in of a host to the functions of the EXPath File Module 4.0 (<c>http://expath.org/ns/file</c>): the directories that an expression may
/// reach, which of them it may write to, and the budgets of every access. Without a policy (<see cref="XPathEvaluationContext.FileAccess"/> is
/// <see langword="null"/>, the default), every function of the module fails with <c>file:access-denied</c> and nothing about the file system is
/// read, written, listed, or revealed. Immutable and thread-safe.
/// </summary>
/// <remarks>
/// <para>
/// A path is allowed when its canonical form lies inside one of the roots of the kind of access: the read roots for every function that reads or
/// answers a question about the file system, the write roots for every function that creates, changes, or deletes. A write root is not a read
/// root; a host that wants both lists the directory in both. A root directory itself can be read or listed but never be deleted or overwritten.
/// </para>
/// <para>
/// Inside a root, the path that is checked and opened always starts with the root as the host configured it, whatever spelling the expression used.
/// A write root that is not a read root tells nothing about its content: a write that fails there is <c>file:access-denied</c> with one message.
/// </para>
/// <para>
/// A path that has a <c>..</c> segment is refused where it touches the file system, and so is a path with a control character, a colon (except
/// for a Windows drive), a rooted path that is not fully qualified (<c>C:x</c>, <c>\x</c>), a Windows device or UNC prefix, a <c>file:</c> URI with an authority or a query, and any other URI scheme. A symbolic
/// link, a junction, or another reparse point below a root is never followed: a path through one is refused, a listing leaves one out. A refusal is
/// the same <c>file:access-denied</c> whether the target exists or not, and its message does not name the path.
/// </para>
/// <para>
/// Limitations: the check and the use of a path are two steps. <b>No untrusted process may write below a root.</b> On Windows and Linux the
/// opened file is verified to lie below the root before it is read, truncated, or written; an empty file can still have been created outside before
/// that refusal, and listings, questions, <c>file:create-dir</c>, and <c>file:delete</c> have no such check, nor has any function on another
/// platform. A hard link below a root is an ordinary name for its data; the roots themselves are trusted and are not checked for links; a file that
/// is not a regular file (a named pipe, for one) inside a root is the host's to keep out.
/// </para>
/// </remarks>
public sealed class XPathFileAccess
{
    /// <summary>The default of <see cref="MaxReadBytes"/>, one mebibyte.</summary>
    public const long DefaultMaxReadBytes = 1_048_576;

    /// <summary>The default of <see cref="MaxWriteBytes"/>, one mebibyte.</summary>
    public const long DefaultMaxWriteBytes = 1_048_576;

    /// <summary>The default of <see cref="MaxEntries"/>.</summary>
    public const int DefaultMaxEntries = 1_000;

    internal const long DefaultMaxTotalWriteBytes = 16 * DefaultMaxWriteBytes;

    internal const int DefaultMaxCreatedEntries = 1_000;

    /// <summary>Initializes a new instance of the <see cref="XPathFileAccess"/> class.</summary>
    /// <param name="readRoots">The directories that an expression may read from and ask questions about; may be empty when <paramref name="writeRoots"/> is not.</param>
    /// <param name="writeRoots">The directories that an expression may write to, create in, and delete from; <see langword="null"/> or empty for none.</param>
    /// <param name="baseDirectory">The directory that a relative path resolves against, and that <c>file:base-dir</c> and <c>file:current-dir</c> return; <see langword="null"/> for the first root. It must lie inside a root.</param>
    /// <param name="maxReadBytes">The most octets that one read returns or decodes; a file above it is refused, counted while it is read.</param>
    /// <param name="maxWriteBytes">The most octets that one file holds after a write or an append.</param>
    /// <param name="maxEntries">The most entries that one listing returns.</param>
    /// <param name="maxTotalWriteBytes">The most octets that all writes of one evaluation context send together, until <see cref="XPathEvaluationContext.Reset"/>.</param>
    /// <param name="maxCreatedEntries">The most files and directories that one evaluation context creates, until <see cref="XPathEvaluationContext.Reset"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="readRoots"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A root or the base directory is empty or white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException">There is no root, the base directory is outside the roots, or a limit is less than one.</exception>
    public XPathFileAccess(
        IEnumerable<string> readRoots,
        IEnumerable<string>? writeRoots = null,
        string? baseDirectory = null,
        long maxReadBytes = DefaultMaxReadBytes,
        long maxWriteBytes = DefaultMaxWriteBytes,
        int maxEntries = DefaultMaxEntries,
        long maxTotalWriteBytes = DefaultMaxTotalWriteBytes,
        int maxCreatedEntries = DefaultMaxCreatedEntries
    )
    {
        ArgumentNullException.ThrowIfNull(readRoots);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxReadBytes, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxWriteBytes, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxEntries, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTotalWriteBytes, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCreatedEntries, 1);

        ReadRoots = Normalize(readRoots);
        WriteRoots = writeRoots is null ? Normalize([]) : Normalize(writeRoots);
        ArgumentOutOfRangeException.ThrowIfZero(ReadRoots.Count + WriteRoots.Count);

        if (baseDirectory is null)
        {
            BaseDirectory = ReadRoots.Count > 0 ? ReadRoots[0] : WriteRoots[0];
        }
        else
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);

            BaseDirectory = Trim(Path.GetFullPath(baseDirectory));
            var roots = Contains(ReadRoots, BaseDirectory) ? ReadRoots : WriteRoots;
            var index = FindRoot(roots, BaseDirectory);
            ArgumentOutOfRangeException.ThrowIfNegative(index, nameof(baseDirectory));
            BaseDirectory = Rebase(roots[index], BaseDirectory);
        }

        MaxReadBytes = maxReadBytes;
        MaxWriteBytes = maxWriteBytes;
        MaxEntries = maxEntries;
        MaxTotalWriteBytes = maxTotalWriteBytes;
        MaxCreatedEntries = maxCreatedEntries;
    }

    /// <summary>Gets the canonical read roots.</summary>
    public IReadOnlyList<string> ReadRoots { get; }

    /// <summary>Gets the canonical write roots; empty when the host allows no write.</summary>
    public IReadOnlyList<string> WriteRoots { get; }

    /// <summary>Gets the directory that a relative path resolves against.</summary>
    public string BaseDirectory { get; }

    /// <summary>Gets the most octets that one read returns or decodes.</summary>
    public long MaxReadBytes { get; }

    /// <summary>Gets the most octets that one file holds after a write or an append.</summary>
    public long MaxWriteBytes { get; }

    /// <summary>Gets the most entries that one listing returns.</summary>
    public int MaxEntries { get; }

    /// <summary>Gets the most octets that all writes of one evaluation context send together.</summary>
    public long MaxTotalWriteBytes { get; }

    /// <summary>Gets the most files and directories that one evaluation context creates.</summary>
    public int MaxCreatedEntries { get; }

    internal static StringComparison Comparison { get; } =
        Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    // The path without a trailing separator, except for the root of the file system.
    internal static string Trim(string full)
    {
        var root = Path.GetPathRoot(full);
        return full.Length > (root?.Length ?? 0)
            ? full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            : full;
    }

    // Whether the full path is the root or lies below it, compared as whole segments: /a/root-evil is not inside /a/root.
    internal static bool Contains(IReadOnlyList<string> roots, string full) => FindRoot(roots, full) >= 0;

    // The root in the spelling of the path comes first: in a case-sensitive directory, two roots can differ in the case only.
    internal static int FindRoot(IReadOnlyList<string> roots, string full)
    {
        var exact = IndexOfRoot(roots, full, StringComparison.Ordinal);
        return exact >= 0 ? exact : IndexOfRoot(roots, full, Comparison);
    }

    internal static int IndexOfRoot(IReadOnlyList<string> roots, string full, StringComparison comparison)
    {
        for (var i = 0; i < roots.Count; i++)
        {
            var root = roots[i];
            if (string.Equals(root, full, comparison))
            {
                return i;
            }

            var prefix =
                root[root.Length - 1] == Path.DirectorySeparatorChar ? root : root + Path.DirectorySeparatorChar;
            if (full.StartsWith(prefix, comparison))
            {
                return i;
            }
        }

        return -1;
    }

    // The configured spelling of the root, then the rest of the path: a root is matched ignoring case on Windows, and in a case-sensitive
    // directory the spelling of the expression would name another directory.
    internal static string Rebase(string root, string full) =>
        full.Length <= root.Length
            ? root
            : Path.Combine(
                root,
                full.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            );

    private static ReadOnlyCollection<string> Normalize(IEnumerable<string> roots)
    {
        var list = new List<string>();
        foreach (var root in roots)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(root);

            list.Add(Trim(Path.GetFullPath(root)));
        }

        return new ReadOnlyCollection<string>(list);
    }
}
