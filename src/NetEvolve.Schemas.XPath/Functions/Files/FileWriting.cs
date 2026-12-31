namespace NetEvolve.Schemas.XPath.Functions.Files;

// The signature of every body is the one of FileImplementation, so a function that needs no context, policy, or arguments still takes them.
#pragma warning disable IDE0060
using System;
using System.IO;
using System.Text;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binary;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The functions that create, change, or delete. Each one needs a write root, refuses a root directory itself, and checks the size against
/// <see cref="XPathFileAccess.MaxWriteBytes"/> before it opens the target, so a refused write leaves no file behind.
/// </summary>
internal static class FileWriting
{
    // file:write-text($file, $value, $encoding), file:append-text
    internal static XdmSequence WriteText(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a) =>
        Text(c, p, a, append: false, lines: false);

    internal static XdmSequence AppendText(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a) =>
        Text(c, p, a, append: true, lines: false);

    // file:write-text-lines($file, $lines, $encoding), file:append-text-lines
    internal static XdmSequence WriteTextLines(
        XPathEvaluationContext c,
        XPathFileAccess p,
        ReadOnlySpan<XdmSequence> a
    ) => Text(c, p, a, append: false, lines: true);

    internal static XdmSequence AppendTextLines(
        XPathEvaluationContext c,
        XPathFileAccess p,
        ReadOnlySpan<XdmSequence> a
    ) => Text(c, p, a, append: true, lines: true);

    // file:write-binary($file, $value, $offset := ()), file:append-binary
    internal static XdmSequence WriteBinary(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        var target = Target(p, a[0]);
        _ = BinaryArguments.TryBinary(a[1], out var value);
        var data = value.AsSpan().ToArray();
        var offsetArgument = BinaryArguments.Optional(a, 2);
        if (offsetArgument.IsEmpty)
        {
            Store(c, p, target, data, append: false);
            return XdmSequence.Empty;
        }

        var offset = BinaryArguments.Int(offsetArgument);
        var size = Size(target);
        if (offset < 0 || offset > size)
        {
            throw FileErrors.OutOfRange();
        }

        var start = (long)offset;
        if (Math.Max(size, start + data.Length) > p.MaxWriteBytes)
        {
            throw FileErrors.Limit("the file would be larger than the write limit.");
        }

        Open(target, FileMode.OpenOrCreate, stream =>
        {
            _ = stream.Seek(start, SeekOrigin.Begin);
            stream.Write(data, 0, data.Length);
        });
        c.Charge((data.Length / 1024) + 1);
        return XdmSequence.Empty;
    }

    internal static XdmSequence AppendBinary(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        var target = Target(p, a[0]);
        _ = BinaryArguments.TryBinary(a[1], out var value);
        Store(c, p, target, value.AsSpan().ToArray(), append: true);
        return XdmSequence.Empty;
    }

    // file:create-dir($dir): the missing parents too, one level at a time.
    internal static XdmSequence CreateDir(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        var path = FileGuard.Resolve(p, FilePaths.Text(a[0]), FileAccessKind.Write, touchesFileSystem: true);
        var root = p.WriteRoots[XPathFileAccess.IndexOfRoot(p.WriteRoots, path.Full)];
        var current = root;
        var relative = path
            .Full.Substring(root.Length)
            .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        foreach (var segment in relative)
        {
            if (segment.Length == 0)
            {
                continue;
            }

            current = Path.Combine(current, segment);
            var attributes = FileGuard.Attributes(current);
            if (attributes is null)
            {
                try
                {
                    _ = Directory.CreateDirectory(current);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    throw FileErrors.Io("The directory could not be created.");
                }
            }
            else if ((attributes.Value & FileAttributes.Directory) == 0)
            {
                throw FileErrors.Exists();
            }
        }

        c.Charge(relative.Length + 1);
        return XdmSequence.Empty;
    }

    // file:delete($path, $recursive := false()): a file, or an empty directory; a link is never followed and a root is never deleted.
    internal static XdmSequence Delete(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        if (FilePaths.OptionalBoolean(a, 1))
        {
            throw FileErrors.Denied("a recursive deletion is not available.");
        }

        var path = FileGuard.Resolve(p, FilePaths.Text(a[0]), FileAccessKind.Write, touchesFileSystem: true);
        if (path.IsRoot)
        {
            throw FileErrors.Denied("a root directory cannot be deleted.");
        }

        var attributes = FileGuard.Attributes(path.Full);
        if (attributes is null)
        {
            return XdmSequence.Empty;
        }

        try
        {
            if ((attributes.Value & FileAttributes.Directory) != 0)
            {
                foreach (var _ in Directory.EnumerateFileSystemEntries(path.Full))
                {
                    throw FileErrors.IsDir("The directory is not empty.");
                }

                Directory.Delete(path.Full, recursive: false);
            }
            else
            {
                File.Delete(path.Full);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw FileErrors.Io("The path could not be deleted.");
        }

        c.Charge(1);
        return XdmSequence.Empty;
    }

    /// <summary>The functions that this implementation does not offer: they are registered, so that a call is a clear refusal and not an unknown function.</summary>
    internal static XdmSequence Deferred(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a) =>
        throw FileErrors.Denied("this function is not available.");

    private static XdmSequence Text(
        XPathEvaluationContext context,
        XPathFileAccess policy,
        ReadOnlySpan<XdmSequence> arguments,
        bool append,
        bool lines
    )
    {
        var target = Target(policy, arguments[0]);
        var encoding = FileReading.EncodingName(arguments, 2);
        var text = new StringBuilder();
        if (lines)
        {
            for (var i = 0; i < arguments[1].Count; i++)
            {
                _ = arguments[1][i].TryGetString(out var line);
                _ = text.Append(line).Append(Environment.NewLine);
            }
        }
        else
        {
            _ = text.Append(FilePaths.Text(arguments[1]));
        }

        // The limit is checked on the count of the characters first, so a huge string is not encoded to be refused.
        if (text.Length / 4 > policy.MaxWriteBytes)
        {
            throw FileErrors.Limit("the text is larger than the write limit.");
        }

        Store(context, policy, target, FileReading.Encode(text.ToString(), encoding), append);
        return XdmSequence.Empty;
    }

    // The checks that every write shares: a write root, no root directory, no directory, and an existing parent.
    private static GuardedPath Target(XPathFileAccess policy, in XdmSequence argument)
    {
        var path = FileGuard.Resolve(policy, FilePaths.Text(argument), FileAccessKind.Write, touchesFileSystem: true);
        if (path.IsRoot)
        {
            throw FileErrors.Denied("a root directory cannot be written.");
        }

        if (FileGuard.Attributes(path.Full) is { } attributes && (attributes & FileAttributes.Directory) != 0)
        {
            throw FileErrors.IsDir("The path points to a directory.");
        }

        var parent = Path.GetDirectoryName(path.Full);
        if (
            parent is null
            || FileGuard.Attributes(parent) is not { } parentAttributes
            || (parentAttributes & FileAttributes.Directory) == 0
        )
        {
            throw FileErrors.NoDir("The parent directory does not exist.");
        }

        return path;
    }

    private static long Size(GuardedPath target)
    {
        try
        {
            return FileGuard.Attributes(target.Full) is null ? 0 : new FileInfo(target.Full).Length;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw FileErrors.Io("The size could not be read.");
        }
    }

    private static void Store(
        XPathEvaluationContext context,
        XPathFileAccess policy,
        GuardedPath target,
        byte[] data,
        bool append
    )
    {
        // Every check precedes the open: a refused write creates nothing and truncates nothing.
        var existing = append ? Size(target) : 0;
        if (data.Length > policy.MaxWriteBytes || existing + data.Length > policy.MaxWriteBytes)
        {
            throw FileErrors.Limit("the file would be larger than the write limit.");
        }

        Open(target, append ? FileMode.OpenOrCreate : FileMode.Create, stream =>
        {
            if (append)
            {
                // The length is read again from the open file, so a file that grew since the probe is still bounded.
                if (stream.Length + data.Length > policy.MaxWriteBytes)
                {
                    throw FileErrors.Limit("the file would be larger than the write limit.");
                }

                _ = stream.Seek(0, SeekOrigin.End);
            }

            stream.Write(data, 0, data.Length);
        });
        context.Charge((data.Length / 1024) + 1);
    }

    private static void Open(GuardedPath target, FileMode mode, Action<FileStream> action)
    {
        try
        {
            using var stream = new FileStream(target.Full, mode, FileAccess.Write, FileShare.Read, 4096);
            action(stream);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw FileErrors.Io("The file could not be written.");
        }
    }
}
