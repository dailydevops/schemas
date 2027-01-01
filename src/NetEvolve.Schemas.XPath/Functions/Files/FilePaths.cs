namespace NetEvolve.Schemas.XPath.Functions.Files;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
// The signature of every body is the one of FileImplementation, so a function that needs no context, policy, or arguments still takes them.
#pragma warning disable IDE0060
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Text.CharClasses;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.DateTime;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The path functions and the questions about the file system of the EXPath File Module 4.0. Every path goes through <see cref="FileGuard"/>: the
/// functions that work on the text (<c>name</c>, <c>is-absolute</c>) need the opt-in as well, and the others only answer for paths inside the roots.
/// </summary>
internal static class FilePaths
{
    private static readonly bool IsWindows = Path.DirectorySeparatorChar == '\\';

    internal static string Text(in XdmSequence argument)
    {
        _ = argument[0].TryGetString(out var text);
        return text!;
    }

    internal static string? OptionalText(ReadOnlySpan<XdmSequence> arguments, int index)
    {
        if (index >= arguments.Length || arguments[index].IsEmpty)
        {
            return null;
        }

        _ = arguments[index][0].TryGetString(out var text);
        return text;
    }

    internal static bool OptionalBoolean(ReadOnlySpan<XdmSequence> arguments, int index)
    {
        if (index >= arguments.Length || arguments[index].IsEmpty)
        {
            return false;
        }

        _ = arguments[index][0].TryGetBoolean(out var flag);
        return flag;
    }

    internal static XdmSequence String(string value) => XdmSequence.Create(XdmItem.FromString(value));

    internal static XdmSequence Boolean(bool value) => XdmSequence.Create(XdmItem.FromBoolean(value));

    // file:dir-separator(), file:path-separator(), file:line-separator()
    internal static XdmSequence DirSeparator(
        XPathEvaluationContext c,
        XPathFileAccess p,
        ReadOnlySpan<XdmSequence> a
    ) => String(Path.DirectorySeparatorChar.ToString());

    internal static XdmSequence PathSeparator(
        XPathEvaluationContext c,
        XPathFileAccess p,
        ReadOnlySpan<XdmSequence> a
    ) => String(Path.PathSeparator.ToString());

    internal static XdmSequence LineSeparator(
        XPathEvaluationContext c,
        XPathFileAccess p,
        ReadOnlySpan<XdmSequence> a
    ) => String(Environment.NewLine);

    // file:base-dir(), file:current-dir(): the directory that the host configured, never the directory of the process.
    internal static XdmSequence BaseDirectory(
        XPathEvaluationContext c,
        XPathFileAccess p,
        ReadOnlySpan<XdmSequence> a
    ) => String(Directory(p.BaseDirectory));

    // file:name($path)
    internal static XdmSequence Name(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        var path = Text(a[0]).TrimEnd('/', IsWindows ? '\\' : '/');
        if (path.Length == 0 || (IsWindows && path.Length == 2 && path[1] == ':'))
        {
            return String(string.Empty);
        }

        var cut = IsWindows ? path.LastIndexOfAny(['/', '\\']) : path.AsSpan().LastIndexOf('/');
        var name = path.Substring(cut + 1);

        // The name of a file URI is its last segment with the escapes resolved. Text only: nothing is looked up, and an escape that is not valid stays as written.
        return String(path.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ? Unescape(name) : name);
    }

    // An escape that FileGuard.Decode refuses (bad hex, invalid UTF-8, a control character) leaves the name as written, and so does one that would put a separator or a character that XML does not allow into the name.
    private static string Unescape(string segment)
    {
        if (segment.AsSpan().IndexOf('%') < 0)
        {
            return segment;
        }

        try
        {
            var decoded = FileGuard.Decode(segment);
            var characters = decoded.AsSpan();
            var index = 0;
            while (index < characters.Length)
            {
                if (!XmlCharClass.IsChar(CodePoints.Next(characters, ref index)))
                {
                    return segment;
                }
            }

            return decoded.AsSpan().IndexOfAny('/', '\\') >= 0 ? segment : decoded;
        }
        catch (XPathException)
        {
            return segment;
        }
    }

    // file:is-absolute($path): the text only; nothing is resolved or looked up.
    internal static XdmSequence IsAbsolute(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a) =>
        Boolean(IsAbsoluteText(Text(a[0])));

    // file:parent($path)
    internal static XdmSequence Parent(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        var path = FileGuard.Resolve(p, Text(a[0]), FileAccessKind.Any, touchesFileSystem: false);
        if (path.IsRoot)
        {
            return XdmSequence.Empty;
        }

        var parent = Path.GetDirectoryName(path.Full);
        return parent is null ? XdmSequence.Empty : String(Directory(parent));
    }

    // file:resolve-path($path, $base)
    internal static XdmSequence ResolvePath(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        var path = Text(a[0]);
        var baseText = OptionalText(a, 1);
        if (baseText is not null && !IsAbsoluteText(baseText))
        {
            throw FileErrors.IsRelative();
        }

        // Checked here too: the combination with a base would turn "\x" into a relative path.
        FileGuard.RejectPartiallyQualified(path);
        var combined = path;
        if (!IsAbsoluteText(path) && baseText is not null)
        {
            var cut = IsWindows ? baseText.LastIndexOfAny(['/', '\\']) : baseText.AsSpan().LastIndexOf('/');
            combined = (cut < 0 ? baseText + Path.DirectorySeparatorChar : baseText.Substring(0, cut + 1)) + path;
        }

        var resolved = FileGuard.Resolve(p, combined, FileAccessKind.Any, touchesFileSystem: false);
        return String(resolved.Trailing ? Directory(resolved.Full) : resolved.Full);
    }

    // file:path-to-uri($path)
    internal static XdmSequence PathToUri(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        var path = FileGuard.Resolve(p, Text(a[0]), FileAccessKind.Any, touchesFileSystem: false);
        var builder = new StringBuilder("file://");
        var segments = path.Full.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        foreach (var segment in segments)
        {
            if (segment.Length == 0)
            {
                continue;
            }

            _ = builder
                .Append('/')
                .Append(
                    IsWindows && segment.Length == 2 && segment[1] == ':' ? segment : Uri.EscapeDataString(segment)
                );
        }

        _ = builder.Append(segments.Length > 0 && builder.Length == "file://".Length ? "/" : string.Empty);
        if (path.Trailing)
        {
            _ = builder.Append('/');
        }

        return XdmSequence.Create(XdmItem.FromAnyUri(builder.ToString()));
    }

    // file:path-to-native($path)
    internal static XdmSequence PathToNative(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        var path = FileGuard.Resolve(p, Text(a[0]), FileAccessKind.Read, touchesFileSystem: true);
        var attributes = FileGuard.Attributes(path.Full) ?? throw FileErrors.NotFound();
        return String((attributes & FileAttributes.Directory) != 0 ? Directory(path.Full) : path.Full);
    }

    // file:exists($path), file:is-dir($path), file:is-file($path): false when the type cannot be determined, but a refusal is not false.
    internal static XdmSequence Exists(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a) =>
        Boolean(Probe(p, a[0]) is not null);

    internal static XdmSequence IsDir(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a) =>
        Boolean(Probe(p, a[0]) is { } attributes && (attributes & FileAttributes.Directory) != 0);

    internal static XdmSequence IsFile(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a) =>
        Boolean(
            Probe(p, a[0]) is { } attributes && (attributes & (FileAttributes.Directory | FileAttributes.Device)) == 0
        );

    // file:size($path, $recursive)
    internal static XdmSequence Size(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        var recursive = OptionalBoolean(a, 1);
        if (recursive)
        {
            FileTrees.RequireExtended(p);
        }

        var path = FileGuard.Resolve(p, Text(a[0]), FileAccessKind.Read, touchesFileSystem: true);
        var attributes = FileGuard.Attributes(path.Full) ?? throw FileErrors.NotFound();
        if ((attributes & FileAttributes.Directory) != 0)
        {
            return XdmSequence.Create(XdmItem.FromInteger(recursive ? FileTrees.TreeSize(c, p, path) : 0));
        }

        try
        {
            return XdmSequence.Create(XdmItem.FromInteger(new FileInfo(path.Full).Length));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw FileErrors.Io("The size could not be read.");
        }
    }

    // file:last-modified($path)
    internal static XdmSequence LastModified(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        var path = FileGuard.Resolve(p, Text(a[0]), FileAccessKind.Read, touchesFileSystem: true);
        if (FileGuard.Attributes(path.Full) is null)
        {
            throw FileErrors.NotFound();
        }

        try
        {
            var utc = new DateTimeOffset(File.GetLastWriteTimeUtc(path.Full), TimeSpan.Zero);
            return XdmSequence.Create(XdmItem.FromDateTime(DateTimeValues.Current(utc, XsdDateTimeKind.DateTime)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentOutOfRangeException)
        {
            throw FileErrors.Io("The time could not be read.");
        }
    }

    // file:list($dir, $recursive, $pattern) and file:children($dir)
    internal static XdmSequence List(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        if (OptionalBoolean(a, 1))
        {
            FileTrees.RequireExtended(p);
            return FileTrees.ListTree(c, p, Text(a[0]), OptionalText(a, 2));
        }

        return Entries(c, p, Text(a[0]), OptionalText(a, 2), absolute: false);
    }

    internal static XdmSequence Children(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a) =>
        Entries(c, p, Text(a[0]), null, absolute: true);

    private static XdmSequence Entries(
        XPathEvaluationContext context,
        XPathFileAccess policy,
        string dir,
        string? pattern,
        bool absolute
    )
    {
        var path = FileGuard.Resolve(policy, dir, FileAccessKind.Read, touchesFileSystem: true);
        var attributes = FileGuard.Attributes(path.Full) ?? throw FileErrors.NotFound();
        if ((attributes & FileAttributes.Directory) == 0)
        {
            throw FileErrors.NoDir("The path is not a directory.");
        }

        var limit = Math.Min(policy.MaxEntries, context.Limits.MaxSequenceSize);
        var names = new List<(string Name, bool IsDirectory)>();
        var scanned = 0;
        try
        {
            foreach (var entry in System.IO.Directory.EnumerateFileSystemEntries(path.Full))
            {
                // A link is neither followed nor named: its target is not the host's to show.
                // Every entry that is met counts against the limit, links included, so the work of a scan is bounded as well.
                if (++scanned > limit)
                {
                    throw FileErrors.Limit("the directory has more entries than the limit allows.");
                }

                var entryAttributes = FileGuard.Attributes(entry);
                if (entryAttributes is null || (entryAttributes.Value & FileAttributes.ReparsePoint) != 0)
                {
                    continue;
                }

                var name = Path.GetFileName(entry);
                names.Add((name, (entryAttributes.Value & FileAttributes.Directory) != 0));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw FileErrors.Io("The directory could not be listed.");
        }

        context.Charge(names.Count + 1);
        names.Sort((x, y) => string.CompareOrdinal(x.Name, y.Name));
        var items = new List<XdmItem>(names.Count);
        foreach (var (name, isDirectory) in names)
        {
            if (pattern is not null && !Glob(pattern, name))
            {
                continue;
            }

            var text = absolute ? Path.Combine(path.Full, name) : name;
            items.Add(XdmItem.FromString(isDirectory ? text + Path.DirectorySeparatorChar : text));
        }

        return XdmSequence.Create([.. items]);
    }

    private static FileAttributes? Probe(XPathFileAccess policy, in XdmSequence argument)
    {
        var path = FileGuard.Resolve(policy, Text(argument), FileAccessKind.Read, touchesFileSystem: true);
        try
        {
            return FileGuard.Attributes(path.Full);
        }
        catch (Errors.XPathException)
        {
            return null;
        }
    }

    internal static string Directory(string full) =>
        full.Length > 0 && full[full.Length - 1] == Path.DirectorySeparatorChar
            ? full
            : full + Path.DirectorySeparatorChar;

    private static bool IsAbsoluteText(string path)
    {
        if (path.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!IsWindows)
        {
            return path.Length > 0 && path[0] == '/';
        }

        return (
                path.Length >= 3
                && (path[0] is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z'))
                && path[1] == ':'
                && (path[2] is '\\' or '/')
            ) || (path.Length >= 2 && path[0] is '\\' or '/' && path[1] is '\\' or '/');
    }

    // The glob syntax of the specification: * matches any number of characters, ? matches exactly one.
    internal static bool Glob(string pattern, string name)
    {
        int p = 0,
            n = 0,
            star = -1,
            mark = 0;
        while (n < name.Length)
        {
            if (p < pattern.Length && (pattern[p] == '?' || pattern[p] == name[n]))
            {
                p++;
                n++;
            }
            else if (p < pattern.Length && pattern[p] == '*')
            {
                star = p++;
                mark = n;
            }
            else if (star >= 0)
            {
                p = star + 1;
                n = ++mark;
            }
            else
            {
                return false;
            }
        }

        while (p < pattern.Length && pattern[p] == '*')
        {
            p++;
        }

        return p == pattern.Length;
    }
}
