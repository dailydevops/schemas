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
        var offsetArgument = BinaryArguments.Optional(a, 2);

        // Whether an offset is accepted depends on the size of the file, so a root that is only written has no offsets.
        if (
            !offsetArgument.IsEmpty
            && !FileGuard.Resolve(p, FilePaths.Text(a[0]), FileAccessKind.Write, touchesFileSystem: false).Readable
        )
        {
            throw FileErrors.HiddenWrite();
        }

        var target = Target(p, a[0]);
        var data = Octets(p, a[1]);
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

        Reserve(c, p, target, data.Length);
        Open(p, target, stream =>
        {
            _ = stream.Seek(start, SeekOrigin.Begin);
            stream.Write(data, 0, data.Length);
        });
        return XdmSequence.Empty;
    }

    internal static XdmSequence AppendBinary(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        var target = Target(p, a[0]);
        Store(c, p, target, Octets(p, a[1]), append: true);
        return XdmSequence.Empty;
    }

    // file:create-dir($dir): the missing parents too, one level at a time.
    internal static XdmSequence CreateDir(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        var path = FileGuard.Resolve(p, FilePaths.Text(a[0]), FileAccessKind.Write, touchesFileSystem: true);
        var root = p.WriteRoots[XPathFileAccess.FindRoot(p.WriteRoots, path.Full)];
        var current = root;
        var relative = path
            .Full.Substring(root.Length)
            .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var reserved = false;
        c.Charge(relative.Length + 1);
        for (var i = 0; i < relative.Length; i++)
        {
            if (relative[i].Length == 0)
            {
                continue;
            }

            current = Path.Combine(current, relative[i]);
            var attributes = FileGuard.Attributes(current);
            if (attributes is null)
            {
                // Everything below a missing directory is missing as well: all of it is counted at once, so a refusal creates nothing.
                if (!reserved && !c.TryReserveFileWrite(p, 0, relative.Length - i))
                {
                    throw path.Reveal(FileErrors.Limit("more entries would be created than the limit allows."));
                }

                reserved = true;
                try
                {
                    _ = Directory.CreateDirectory(current);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    throw path.Reveal(FileErrors.Io("The directory could not be created."));
                }
            }
            else if ((attributes.Value & FileAttributes.Directory) == 0)
            {
                throw path.Reveal(FileErrors.Exists());
            }
        }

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
        if (path.IsRoot || FileGuard.EqualsOrContainsRoot(p, path.Full))
        {
            throw FileErrors.Denied("a root directory cannot be deleted.");
        }

        var attributes = FileGuard.Attributes(path.Full);
        if (attributes is null)
        {
            return XdmSequence.Empty;
        }

        c.Charge(1);
        try
        {
            if ((attributes.Value & FileAttributes.Directory) != 0)
            {
                foreach (var _ in Directory.EnumerateFileSystemEntries(path.Full))
                {
                    throw path.Reveal(FileErrors.IsDir("The directory is not empty."));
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
            throw path.Reveal(FileErrors.Io("The path could not be deleted."));
        }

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
                context.Charge((line!.Length / 1024) + 1);
                Bound(policy, (long)text.Length + line.Length + Environment.NewLine.Length);
                _ = text.Append(line).Append(Environment.NewLine);
            }
        }
        else
        {
            var value = FilePaths.Text(arguments[1]);
            Bound(policy, value.Length);
            _ = text.Append(value);
        }

        Store(context, policy, target, FileReading.Encode(text.ToString(), encoding), append);
        return XdmSequence.Empty;
    }

    // No supported encoding needs less than one octet per character, so the count of the characters refuses before anything is collected or encoded.
    private static void Bound(XPathFileAccess policy, long characters)
    {
        if (characters > policy.MaxWriteBytes)
        {
            throw FileErrors.Limit("the text is larger than the write limit.");
        }
    }

    private static byte[] Octets(XPathFileAccess policy, in XdmSequence argument)
    {
        _ = BinaryArguments.TryBinary(argument, out var value);
        return value.AsSpan().Length > policy.MaxWriteBytes
            ? throw FileErrors.Limit("the data is larger than the write limit.")
            : value.AsSpan().ToArray();
    }

    // The work budget and the totals of the context, charged before the file is opened. A spent total is not given back.
    private static void Reserve(XPathEvaluationContext context, XPathFileAccess policy, GuardedPath target, int bytes)
    {
        context.Charge((bytes / 1024) + 1);
        var entries = FileGuard.Attributes(target.Full) is null ? 1 : 0;
        if (!context.TryReserveFileWrite(policy, bytes, entries))
        {
            throw target.Reveal(
                FileErrors.Limit("the writes of this evaluation are larger or more than the limit allows.")
            );
        }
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
            throw path.Reveal(FileErrors.IsDir("The path points to a directory."));
        }

        var parent = Path.GetDirectoryName(path.Full);
        if (
            parent is null
            || FileGuard.Attributes(parent) is not { } parentAttributes
            || (parentAttributes & FileAttributes.Directory) == 0
        )
        {
            throw path.Reveal(FileErrors.NoDir("The parent directory does not exist."));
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
        if (data.Length > policy.MaxWriteBytes)
        {
            throw FileErrors.Limit("the file would be larger than the write limit.");
        }

        if (append && Size(target) + data.Length > policy.MaxWriteBytes)
        {
            throw target.Reveal(FileErrors.Limit("the file would be larger than the write limit."));
        }

        Reserve(context, policy, target, data.Length);
        Open(policy, target, stream =>
        {
            if (append)
            {
                // The length is read again from the open file, so a file that grew since the probe is still bounded.
                if (stream.Length + data.Length > policy.MaxWriteBytes)
                {
                    throw target.Reveal(FileErrors.Limit("the file would be larger than the write limit."));
                }

                _ = stream.Seek(0, SeekOrigin.End);
            }
            else
            {
                stream.SetLength(0);
            }

            stream.Write(data, 0, data.Length);
        });
    }

    // Nothing is truncated by the open itself: the file that the handle leads to is verified first.
    private static void Open(XPathFileAccess policy, GuardedPath target, Action<FileStream> action)
    {
        var root = policy.WriteRoots[XPathFileAccess.FindRoot(policy.WriteRoots, target.Full)];
        try
        {
            using var stream = new FileStream(
                target.Full,
                FileMode.OpenOrCreate,
                FileAccess.Write,
                FileShare.Read,
                4096
            );
            try
            {
                HandlePath.Verify(stream, root);
            }
            catch (Errors.XPathException) when (!target.Readable)
            {
                throw FileErrors.HiddenWrite();
            }

            action(stream);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw target.Reveal(FileErrors.Io("The file could not be written."));
        }
    }
}
