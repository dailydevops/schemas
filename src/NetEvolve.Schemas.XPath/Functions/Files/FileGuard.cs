namespace NetEvolve.Schemas.XPath.Functions.Files;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// The decision of the host's policy for one path. It canonicalizes the text, compares whole segments with the roots of the kind of access, and refuses
/// what leaves a root or hides in a link. Every refusal is <c>file:access-denied</c> with a reason that does not depend on whether the target exists.
/// </summary>
internal static class FileGuard
{
    private static readonly bool IsWindows = Path.DirectorySeparatorChar == '\\';

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>Resolves a path of an expression to a canonical path that the policy allows.</summary>
    /// <param name="policy">The policy.</param>
    /// <param name="path">The path of the expression: relative, absolute, or a <c>file:</c> URI.</param>
    /// <param name="kind">The kind of access.</param>
    /// <param name="touchesFileSystem">
    /// <see langword="true"/> for a function that opens, probes, or lists: a <c>..</c> segment is refused, and a link below the root is refused.
    /// <see langword="false"/> for a function that works on the text: <c>..</c> is normalized, and the result must still be inside a root.
    /// </param>
    /// <returns>The accepted path.</returns>
    /// <exception cref="Errors.XPathException">The path is not allowed (<c>file:access-denied</c>).</exception>
    internal static GuardedPath Resolve(
        XPathFileAccess policy,
        string path,
        FileAccessKind kind,
        bool touchesFileSystem
    )
    {
        var trailing = path.Length > 0 && IsSeparator(path[path.Length - 1]);
        var full = XPathFileAccess.Trim(ToFullPath(policy, path, touchesFileSystem, ref trailing));

        var root = MatchRoot(policy, full, kind)
            ?? throw FileErrors.Denied("the path is outside the allowed directories.");

        full = XPathFileAccess.Rebase(root, full);

        // Ordinal on purpose: what is not certainly readable tells nothing.
        var readable = XPathFileAccess.IndexOfRoot(policy.ReadRoots, full, StringComparison.Ordinal) >= 0;
        if (touchesFileSystem)
        {
            try
            {
                RejectLinks(root, full);
            }
            catch (Errors.XPathException) when (kind == FileAccessKind.Write && !readable)
            {
                throw FileErrors.HiddenWrite();
            }
        }

        // A root is any configured root, not only the one that matched first: with the roots /data and /data/out, /data/out is a root.
        var isRoot = IsAnyRoot(policy.ReadRoots, full) || IsAnyRoot(policy.WriteRoots, full);
        return new GuardedPath(full, isRoot, trailing, readable);
    }

    /// <summary>Whether a directory is a configured root or has one below it, under any name that the platform can tell is the same directory.</summary>
    internal static bool EqualsOrContainsRoot(XPathFileAccess policy, string full)
    {
        var real = HandlePath.Canonical(full);
        return AnyRootWithin(policy.ReadRoots, full, real) || AnyRootWithin(policy.WriteRoots, full, real);
    }

    private static bool AnyRootWithin(IReadOnlyList<string> roots, string full, string? real)
    {
        for (var i = 0; i < roots.Count; i++)
        {
            // Ignoring case on every platform: a file system may do so wherever it runs, and a refusal too many is harmless.
            if (
                HandlePath.IsWithin(roots[i], full, StringComparison.OrdinalIgnoreCase)
                || (
                    real is not null
                    && HandlePath.Canonical(roots[i]) is { } root
                    && HandlePath.IsWithin(root, real, StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAnyRoot(IReadOnlyList<string> roots, string full)
    {
        for (var i = 0; i < roots.Count; i++)
        {
            if (string.Equals(roots[i], full, XPathFileAccess.Comparison))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the policy's decision for an entry of a directory that a listing met: a link is never listed.</summary>
    internal static bool IsLink(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>Gets the attributes of a path without following a link, <see langword="null"/> when nothing is there.</summary>
    internal static FileAttributes? Attributes(string path)
    {
        try
        {
            return File.GetAttributes(path);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw FileErrors.Io("The file system could not be read.");
        }
    }

    private static bool Has(string text, char c) => text.AsSpan().IndexOf(c) >= 0;

    internal static bool IsSeparator(char c) => c == '/' || (IsWindows && c == '\\');

    private static string ToFullPath(XPathFileAccess policy, string path, bool strict, ref bool trailing)
    {
        if (path.Length == 0)
        {
            return policy.BaseDirectory;
        }

        foreach (var c in path)
        {
            if (c < ' ' || c == '\u007f')
            {
                throw FileErrors.Denied("the path has a control character.");
            }
        }

        if (path.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            path = FromFileUri(path, strict);
            trailing = path.Length > 0 && IsSeparator(path[path.Length - 1]);
        }

        if (!IsWindows && Has(path, '\\'))
        {
            throw FileErrors.Denied("the path has a backslash.");
        }

        for (var i = 0; i < path.Length; i++)
        {
            if (path[i] == ':' && !(IsWindows && i == 1 && IsLetter(path[0])))
            {
                throw FileErrors.Denied("the path has a colon, so it is a URI or a device path.");
            }
        }

        if (IsWindows && path.Length >= 2 && IsSeparator(path[0]) && IsSeparator(path[1]))
        {
            throw FileErrors.Denied("UNC and device paths are not allowed.");
        }

        RejectPartiallyQualified(path);

        if (strict)
        {
            foreach (var segment in path.Split('/', '\\'))
            {
                if (segment == "..")
                {
                    throw FileErrors.Denied("the path has a parent segment.");
                }
            }
        }

        try
        {
            return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(policy.BaseDirectory, path));
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw FileErrors.Denied("the path is not valid.");
        }
    }

    // "C:x" depends on the directory of the process on that drive, and "\x" on its current drive.
    internal static void RejectPartiallyQualified(string path)
    {
        if (
            IsWindows
            && (
                (path.Length >= 1 && IsSeparator(path[0]) && (path.Length == 1 || !IsSeparator(path[1])))
                || (path.Length >= 2 && path[1] == ':' && (path.Length == 2 || !IsSeparator(path[2])))
            )
        )
        {
            throw FileErrors.Denied("a rooted path must be fully qualified.");
        }
    }

    // A file URI is converted by its decoded segments, so an escaped dot or an escaped separator is judged for what it is.
    private static string FromFileUri(string uri, bool strict)
    {
        var rest = uri.Substring("file:".Length);
        if (Has(rest, '?') || Has(rest, '#'))
        {
            throw FileErrors.Denied("a file URI with a query or a fragment is not allowed.");
        }

        if (rest.StartsWith("//", StringComparison.Ordinal))
        {
            var end = rest.AsSpan(2).IndexOf('/');
            end = end < 0 ? -1 : end + 2;
            var authority = end < 0 ? rest.Substring(2) : rest.Substring(2, end - 2);
            if (authority.Length > 0 && !string.Equals(authority, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                throw FileErrors.Denied("a file URI with an authority is not allowed.");
            }

            rest = end < 0 ? string.Empty : rest.Substring(end);
        }

        if (rest.Length == 0 || rest[0] != '/')
        {
            throw FileErrors.Denied("a file URI must have an absolute path.");
        }

        var builder = new StringBuilder();
        var first = true;
        foreach (var raw in rest.Substring(1).Split('/'))
        {
            if (raw.Length == 0)
            {
                continue;
            }

            var segment = Decode(raw);
            if (segment == ".." && strict)
            {
                throw FileErrors.Denied("the path has a parent segment.");
            }

            if (Has(segment, '/') || Has(segment, '\\'))
            {
                throw FileErrors.Denied("a file URI segment has a separator.");
            }

            if (first && IsWindows)
            {
                // A drive letter ("C:") opens a Windows path; anything else has no meaning there.
                if (segment.Length != 2 || segment[1] != ':' || !IsLetter(segment[0]))
                {
                    throw FileErrors.Denied("a file URI must name a drive.");
                }

                _ = builder.Append(segment).Append(Path.DirectorySeparatorChar);
            }
            else
            {
                _ = builder.Append(first && !IsWindows ? "/" : string.Empty).Append(segment);
                _ = builder.Append(Path.DirectorySeparatorChar);
            }

            first = false;
        }

        if (first)
        {
            return IsWindows ? throw FileErrors.Denied("a file URI must name a drive.") : "/";
        }

        // The last separator is only there when the URI ended with a slash.
        if (rest[rest.Length - 1] != '/')
        {
            builder.Length--;
        }

        return builder.ToString();
    }

    private static string Decode(string segment)
    {
        if (!Has(segment, '%'))
        {
            return segment;
        }

        var bytes = new List<byte>(segment.Length);
        for (var i = 0; i < segment.Length; i++)
        {
            if (segment[i] == '%')
            {
                if (
                    i + 2 >= segment.Length
                    || !TryHex(segment[i + 1], out var high)
                    || !TryHex(segment[i + 2], out var low)
                )
                {
                    throw FileErrors.Denied("a file URI has a bad escape.");
                }

                bytes.Add((byte)((high << 4) | low));
                i += 2;
            }
            else if (segment[i] > 0x7F)
            {
                throw FileErrors.Denied("a file URI has a raw non-ASCII character.");
            }
            else
            {
                bytes.Add((byte)segment[i]);
            }
        }

        string text;
        try
        {
            text = StrictUtf8.GetString([.. bytes]);
        }
        catch (DecoderFallbackException)
        {
            throw FileErrors.Denied("a file URI has an invalid escape sequence.");
        }

        foreach (var c in text)
        {
            if (c < ' ' || c == '\u007f')
            {
                throw FileErrors.Denied("the path has a control character.");
            }
        }

        return text;
    }

    private static bool TryHex(char c, out int value)
    {
        value = c switch
        {
            >= '0' and <= '9' => c - '0',
            >= 'a' and <= 'f' => c - 'a' + 10,
            >= 'A' and <= 'F' => c - 'A' + 10,
            _ => -1,
        };
        return value >= 0;
    }

    private static bool IsLetter(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z');

    private static string? MatchRoot(XPathFileAccess policy, string full, FileAccessKind kind)
    {
        if (kind != FileAccessKind.Write)
        {
            var index = XPathFileAccess.FindRoot(policy.ReadRoots, full);
            if (index >= 0)
            {
                return policy.ReadRoots[index];
            }
        }

        if (kind != FileAccessKind.Read)
        {
            var index = XPathFileAccess.FindRoot(policy.WriteRoots, full);
            if (index >= 0)
            {
                return policy.WriteRoots[index];
            }
        }

        return null;
    }

    // Walks the components below the root and refuses the first link or reparse point. A component that does not exist ends the walk: nothing
    // below it exists either, and a dangling link is a component that exists as a link, so it is met before. A component that is a file ends
    // the walk as well, because nothing can be below it. Anything that cannot be inspected is a refusal, never an acceptance.
    private static void RejectLinks(string root, string full)
    {
        if (full.Length <= root.Length)
        {
            return;
        }

        var current = root;
        var relative = full.Substring(root.Length)
            .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        foreach (var segment in relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (segment.Length == 0)
            {
                continue;
            }

            current = Path.Combine(current, segment);
            FileAttributes attributes;
            try
            {
                attributes = File.GetAttributes(current);
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
            {
                return;
            }
            catch (Exception e)
                when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                throw FileErrors.Denied("a path component cannot be inspected.");
            }

            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw FileErrors.Denied("a link below a root is not followed.");
            }

            if ((attributes & FileAttributes.Directory) == 0)
            {
                return;
            }
        }
    }
}
