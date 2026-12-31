namespace NetEvolve.Schemas.XPath.Functions.Files;

// The signature of every body is the one of FileImplementation, so a function that needs no context or arguments still takes them.
#pragma warning disable IDE0060
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Arrays;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The functions of the File Module that need <see cref="XPathFileAccess.AllowExtendedFunctions"/>: they walk a tree, copy or move one, delete one, create
/// temporary files, and write serialized items. Every one starts with the check of the opt-in, before the arguments are looked at, and works inside the
/// roots: the source of a copy is read, the target of a copy and of a move is written, the source of a move is both, and no link is followed or copied.
/// A walk counts every entry that it meets against <see cref="XPathFileAccess.MaxEntries"/> while it walks, not afterwards.
/// </summary>
internal static class FileTrees
{
    private const int NameLength = 16;
    private const int MaxAffixLength = 64;
    private const int Attempts = 8;

    /// <summary>Refuses a call when the host has not opted in to the extended functions.</summary>
    /// <param name="policy">The policy.</param>
    /// <exception cref="Errors.XPathException">The opt-in is missing (<c>file:access-denied</c>).</exception>
    internal static void RequireExtended(XPathFileAccess policy)
    {
        if (!policy.AllowExtendedFunctions)
        {
            throw FileErrors.Denied("the host has not enabled the extended file functions.");
        }
    }

    private readonly struct TreeEntry(string full, bool isDirectory, bool isLink, int depth)
    {
        internal string Full { get; } = full;

        internal bool IsDirectory { get; } = isDirectory;

        internal bool IsLink { get; } = isLink;

        internal int Depth { get; } = depth;
    }

    // The entries below a directory in a stable order (each directory sorted by name, a directory before its content). A link is never entered; every
    // entry that is met counts against the limit when it is read, so a wide or deep tree stops the walk early.
    private static List<TreeEntry> Walk(
        XPathEvaluationContext context,
        XPathFileAccess policy,
        string root,
        int maxDepth,
        Func<string, bool>? recurse,
        bool includeLinks
    )
    {
        var limit = Math.Min(policy.MaxEntries, context.Limits.MaxSequenceSize);
        var scanned = 0;
        var linkRoot = XPathFileAccess.Contains(policy.ReadRoots, root)
            ? policy.ReadRoots[XPathFileAccess.FindRoot(policy.ReadRoots, root)]
            : policy.WriteRoots[XPathFileAccess.FindRoot(policy.WriteRoots, root)];
        var result = new List<TreeEntry>();
        var stack = new Stack<TreeEntry>();
        Push(stack, root, 0, limit, ref scanned);
        while (stack.Count > 0)
        {
            var entry = stack.Pop();
            context.Charge(1);
            if (!entry.IsLink || includeLinks)
            {
                result.Add(entry);
            }

            if (!entry.IsDirectory || entry.IsLink || entry.Depth >= maxDepth)
            {
                continue;
            }

            if (recurse is not null)
            {
                if (!recurse(FilePaths.Directory(entry.Full)))
                {
                    continue;
                }

                // The callback is code of the expression and can have replaced the directory by a link since it was read: the way to it is checked again.
                FileGuard.RejectLinks(linkRoot, entry.Full);
            }

            Push(stack, entry.Full, entry.Depth + 1, limit, ref scanned);
        }

        return result;
    }

    private static void Push(Stack<TreeEntry> stack, string directory, int depth, int limit, ref int scanned)
    {
        var children = new List<TreeEntry>();
        try
        {
            foreach (var path in Directory.EnumerateFileSystemEntries(directory))
            {
                if (++scanned > limit)
                {
                    throw FileErrors.Limit("the tree has more entries than the limit allows.");
                }

                var attributes = FileGuard.Attributes(path);
                if (attributes is null)
                {
                    continue;
                }

                var isLink = (attributes.Value & FileAttributes.ReparsePoint) != 0;
                children.Add(new(path, !isLink && (attributes.Value & FileAttributes.Directory) != 0, isLink, depth));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw FileErrors.Io("The directory could not be listed.");
        }

        children.Sort((x, y) => string.CompareOrdinal(Path.GetFileName(x.Full), Path.GetFileName(y.Full)));
        for (var i = children.Count - 1; i >= 0; i--)
        {
            stack.Push(children[i]);
        }
    }

    // ----- file:descendants, and the recursive forms of file:size, file:list, file:delete

    // file:descendants($dir, $options := {}): { depth, filter, recurse }
    internal static XdmSequence Descendants(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        RequireExtended(p);
        var path = FileGuard.Resolve(p, FilePaths.Text(a[0]), FileAccessKind.Read, touchesFileSystem: true);
        var attributes = FileGuard.Attributes(path.Full) ?? throw FileErrors.NotFound();
        if ((attributes & FileAttributes.Directory) == 0)
        {
            throw FileErrors.NoDir("The path is not a directory.");
        }

        var maxDepth = int.MaxValue;
        XdmFunction? filter = null;
        XdmFunction? recurse = null;
        if (a.Length > 1 && !a[1].IsEmpty)
        {
            if (!XdmMap.TryRead(a[1], out var options) || options is null)
            {
                throw Errors.XPathErrors.Exception(Errors.XPathErrorCodes.XPTY0004);
            }

            if (options.TryGet(XdmItem.FromString("depth"), out var depth) && !depth.IsEmpty)
            {
                maxDepth =
                    depth.Count == 1 && depth[0].TryGetInteger(out var value) && value >= 0
                        ? (int)Math.Min(value, int.MaxValue - 1)
                        : throw Errors.XPathErrors.Exception(Errors.XPathErrorCodes.XPTY0004);
            }

            if (options.TryGet(XdmItem.FromString("filter"), out var filterValue) && !filterValue.IsEmpty)
            {
                filter = Callbacks.Require(filterValue, 1);
            }

            if (options.TryGet(XdmItem.FromString("recurse"), out var recurseValue) && !recurseValue.IsEmpty)
            {
                recurse = Callbacks.Require(recurseValue, 1);
            }
        }

        var call = new XdmSequence[1];
        Func<string, bool>? decide = recurse is null
            ? null
            : directory =>
            {
                call[0] = FilePaths.String(directory);
                return Callbacks.Truth(Callbacks.Call(recurse, c, call), c);
            };
        var entries = Walk(c, p, path.Full, maxDepth, decide, includeLinks: false);
        var items = new List<XdmItem>(entries.Count);
        foreach (var entry in entries)
        {
            var text = entry.IsDirectory ? FilePaths.Directory(entry.Full) : entry.Full;
            if (filter is not null)
            {
                call[0] = FilePaths.String(text);
                if (!Callbacks.Truth(Callbacks.Call(filter, c, call), c))
                {
                    continue;
                }
            }

            items.Add(XdmItem.FromString(text));
        }

        return XdmSequence.Create([.. items]);
    }

    internal static long TreeSize(XPathEvaluationContext c, XPathFileAccess p, GuardedPath path)
    {
        var total = 0L;
        foreach (var entry in Walk(c, p, path.Full, int.MaxValue, null, includeLinks: false))
        {
            if (!entry.IsDirectory)
            {
                total += SizeOf(entry.Full);
            }
        }

        return total;
    }

    internal static XdmSequence ListTree(XPathEvaluationContext c, XPathFileAccess p, string dir, string? pattern)
    {
        var path = FileGuard.Resolve(p, dir, FileAccessKind.Read, touchesFileSystem: true);
        var attributes = FileGuard.Attributes(path.Full) ?? throw FileErrors.NotFound();
        if ((attributes & FileAttributes.Directory) == 0)
        {
            throw FileErrors.NoDir("The path is not a directory.");
        }

        var items = new List<XdmItem>();
        foreach (var entry in Walk(c, p, path.Full, int.MaxValue, null, includeLinks: false))
        {
            if (pattern is not null && !FilePaths.Glob(pattern, Path.GetFileName(entry.Full)))
            {
                continue;
            }

            var relative = entry.Full.Substring(path.Full.Length).TrimStart(Path.DirectorySeparatorChar);
            items.Add(XdmItem.FromString(entry.IsDirectory ? relative + Path.DirectorySeparatorChar : relative));
        }

        return XdmSequence.Create([.. items]);
    }

    // The whole tree is walked, and bounded, before the first entry is deleted. A link below the directory is removed itself, never its target.
    internal static void DeleteTree(XPathEvaluationContext c, XPathFileAccess p, GuardedPath path)
    {
        List<TreeEntry> entries;
        try
        {
            entries = Walk(c, p, path.Full, int.MaxValue, null, includeLinks: true);
        }
        catch (Errors.XPathException) when (!path.Readable)
        {
            throw FileErrors.HiddenWrite();
        }

        try
        {
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                var entry = entries[i];
                if (entry.IsLink)
                {
                    RemoveLink(entry.Full);
                }
                else if (entry.IsDirectory)
                {
                    Directory.Delete(entry.Full, recursive: false);
                }
                else
                {
                    File.Delete(entry.Full);
                }
            }

            Directory.Delete(path.Full, recursive: false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw path.Reveal(FileErrors.Io("The path could not be deleted."));
        }
    }

    private static void RemoveLink(string full)
    {
        try
        {
            File.Delete(full);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Directory.Delete(full, recursive: false);
        }
    }

    private static long SizeOf(string full)
    {
        try
        {
            return new FileInfo(full).Length;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw FileErrors.Io("The size could not be read.");
        }
    }

    // ----- file:copy and file:move

    // file:copy($source, $target): a file over a file, into a directory, or a directory tree to a new path or into an existing directory.
    internal static XdmSequence Copy(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        RequireExtended(p);
        var source = FileGuard.Resolve(p, FilePaths.Text(a[0]), FileAccessKind.Read, touchesFileSystem: true);
        var target = FileGuard.Resolve(p, FilePaths.Text(a[1]), FileAccessKind.Write, touchesFileSystem: true);
        c.Charge(1);
        var attributes = FileGuard.Attributes(source.Full) ?? throw FileErrors.NotFound();
        var isDirectory = (attributes & FileAttributes.Directory) != 0;
        var final = FinalTarget(p, source, isDirectory, target);
        if (IsSame(final.Full, source.Full))
        {
            return XdmSequence.Empty;
        }

        if (isDirectory && IsInside(final.Full, source.Full))
        {
            throw Cyclic();
        }

        var finalAttributes = FileGuard.Attributes(final.Full);
        if (finalAttributes is { } existing && ((existing & FileAttributes.Directory) != 0) != isDirectory)
        {
            throw final.Reveal(isDirectory ? FileErrors.Exists() : FileErrors.IsDir("The target is a directory."));
        }

        var entries = isDirectory
            ? Walk(c, p, source.Full, int.MaxValue, null, includeLinks: false)
            : [new TreeEntry(source.Full, false, false, 0)];

        // Everything that is counted is counted before anything is created, so a refused copy leaves nothing behind.
        var bytes = 0L;
        var created = isDirectory && finalAttributes is null ? 1 : 0;
        var destinations = new GuardedPath[entries.Count];
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            created++;

            // Every destination is checked here, so a name or a link that the guard refuses stops the copy before the first entry is created.
            destinations[i] = isDirectory
                ? FileGuard.Resolve(
                    p,
                    Path.Combine(
                        final.Full,
                        entry.Full.Substring(source.Full.Length).TrimStart(Path.DirectorySeparatorChar)
                    ),
                    FileAccessKind.Write,
                    touchesFileSystem: true
                )
                : final;
            if (!entry.IsDirectory)
            {
                var size = SizeOf(entry.Full);
                if (size > p.MaxWriteBytes)
                {
                    throw final.Reveal(FileErrors.Limit("a file would be larger than the write limit."));
                }

                bytes += size;
            }
        }

        var parent = Path.GetDirectoryName(final.Full)!;
        created += MissingDirectories(parent);
        c.Charge((int)Math.Min((bytes / 1024) + entries.Count + 1, int.MaxValue));
        if (!c.TryReserveFileWrite(p, bytes, created))
        {
            throw final.Reveal(
                FileErrors.Limit("the writes of this evaluation are larger or more than the limit allows.")
            );
        }

        CreateDirectory(final, parent);
        var readRoot = p.ReadRoots[XPathFileAccess.FindRoot(p.ReadRoots, source.Full)];
        if (!isDirectory)
        {
            CopyFile(p, source.Full, readRoot, final);
            return XdmSequence.Empty;
        }

        CreateDirectory(final, final.Full);
        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].IsDirectory)
            {
                CreateDirectory(final, destinations[i].Full);
            }
            else
            {
                CopyFile(p, entries[i].Full, readRoot, destinations[i]);
            }
        }

        return XdmSequence.Empty;
    }

    // file:move($source, $target): a rename inside the roots; the source needs a read root and a write root, so nothing leaves a tree that is only readable
    // and nothing is revealed from one that is only writable.
    internal static XdmSequence Move(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        RequireExtended(p);
        var text = FilePaths.Text(a[0]);
        _ = FileGuard.Resolve(p, text, FileAccessKind.Read, touchesFileSystem: true);
        var source = FileGuard.Resolve(p, text, FileAccessKind.Write, touchesFileSystem: true);
        var target = FileGuard.Resolve(p, FilePaths.Text(a[1]), FileAccessKind.Write, touchesFileSystem: true);
        if (source.IsRoot || FileGuard.EqualsOrContainsRoot(p, source.Full))
        {
            throw FileErrors.Denied("a root directory cannot be moved.");
        }

        c.Charge(1);
        var attributes = FileGuard.Attributes(source.Full) ?? throw FileErrors.NotFound();
        var isDirectory = (attributes & FileAttributes.Directory) != 0;
        var final = FinalTarget(p, source, isDirectory, target);
        if (IsSame(final.Full, source.Full))
        {
            return XdmSequence.Empty;
        }

        if (isDirectory && IsInside(final.Full, source.Full))
        {
            throw Cyclic();
        }

        var finalAttributes = FileGuard.Attributes(final.Full);
        if (finalAttributes is { } existing)
        {
            // A file replaces a file; nothing else is merged or replaced.
            if (isDirectory || (existing & FileAttributes.Directory) != 0)
            {
                throw final.Reveal(isDirectory ? FileErrors.Exists() : FileErrors.IsDir("The target is a directory."));
            }
        }

        var parent = Path.GetDirectoryName(final.Full)!;
        var missing = MissingDirectories(parent);

        // A rename inside a root stays on its volume. Between two roots it may be a copy, which the platform does for a file, so the file is charged
        // as a write: its size is bound by the write limit and counts against the totals.
        var bytes = 0L;
        if (
            !isDirectory
            && XPathFileAccess.FindRoot(p.WriteRoots, source.Full) != XPathFileAccess.FindRoot(p.WriteRoots, final.Full)
        )
        {
            bytes = SizeOf(source.Full);
            if (bytes > p.MaxWriteBytes)
            {
                throw final.Reveal(FileErrors.Limit("a file would be larger than the write limit."));
            }
        }

        if ((missing > 0 || bytes > 0) && !c.TryReserveFileWrite(p, bytes, missing))
        {
            throw final.Reveal(
                FileErrors.Limit("the writes of this evaluation are larger or more than the limit allows.")
            );
        }

        CreateDirectory(final, parent);
        try
        {
            if (isDirectory)
            {
                Directory.Move(source.Full, final.Full);
            }
            else
            {
#if NET
                File.Move(source.Full, final.Full, overwrite: true);
#else
                if (finalAttributes is not null)
                {
                    File.Delete(final.Full);
                }

                File.Move(source.Full, final.Full);
#endif
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw final.Reveal(FileErrors.Io("The path could not be moved."));
        }

        return XdmSequence.Empty;
    }

    // Where the source ends up: the target itself, or the target directory plus the name of the source.
    private static GuardedPath FinalTarget(
        XPathFileAccess policy,
        GuardedPath source,
        bool isDirectory,
        GuardedPath target
    )
    {
        var attributes = FileGuard.Attributes(target.Full);
        if (attributes is { } existing && (existing & FileAttributes.Directory) != 0)
        {
            return FileGuard.Resolve(
                policy,
                Path.Combine(target.Full, Path.GetFileName(source.Full)),
                FileAccessKind.Write,
                touchesFileSystem: true
            );
        }

        if (attributes is not null && isDirectory)
        {
            throw target.Reveal(FileErrors.Exists());
        }

        return target.IsRoot ? throw FileErrors.Denied("a root directory cannot be replaced.") : target;
    }

    private static bool IsSame(string left, string right) => string.Equals(left, right, XPathFileAccess.Comparison);

    private static bool IsInside(string path, string directory) =>
        path.StartsWith(
            directory[directory.Length - 1] == Path.DirectorySeparatorChar
                ? directory
                : directory + Path.DirectorySeparatorChar,
            XPathFileAccess.Comparison
        );

    private static Errors.XPathException Cyclic() => FileErrors.Cyclic();

    // The number of directories that do not exist yet on the way to this one.
    private static int MissingDirectories(string directory)
    {
        var count = 0;
        for (
            var current = directory;
            current is not null && FileGuard.Attributes(current) is null;
            current = Path.GetDirectoryName(current)
        )
        {
            count++;
        }

        return count;
    }

    private static void CreateDirectory(GuardedPath context, string directory)
    {
        try
        {
            _ = Directory.CreateDirectory(directory);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw context.Reveal(FileErrors.Io("The directory could not be created."));
        }
    }

    // The octets are counted while they are copied, so a file that grew after it was measured is still bounded.
    private static void CopyFile(XPathFileAccess policy, string source, string readRoot, GuardedPath target)
    {
        try
        {
            using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 4096);
            HandlePath.Verify(input, readRoot);
            FileWriting.Open(policy, target, stream =>
            {
                stream.SetLength(0);
                var buffer = new byte[81920];
                long copied = 0;
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    copied += read;
                    if (copied > policy.MaxWriteBytes)
                    {
                        throw target.Reveal(FileErrors.Limit("a file would be larger than the write limit."));
                    }

                    stream.Write(buffer, 0, read);
                }
            });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw target.Reveal(FileErrors.Io("The file could not be copied."));
        }
    }

    // ----- file:create-temp-file, file:create-temp-dir, file:temp-dir, file:list-roots

    internal static XdmSequence CreateTempFile(
        XPathEvaluationContext c,
        XPathFileAccess p,
        ReadOnlySpan<XdmSequence> a
    ) => CreateTemp(c, p, a, directory: false);

    internal static XdmSequence CreateTempDir(
        XPathEvaluationContext c,
        XPathFileAccess p,
        ReadOnlySpan<XdmSequence> a
    ) => CreateTemp(c, p, a, directory: true);

    // file:create-temp-xxx($prefix := "", $suffix := "", $dir := file:temp-dir()): a fresh name from a random part between prefix and suffix, created
    // new, in a directory of a write root. The prefix and the suffix are parts of one name: no separator, colon, or control character.
    private static XdmSequence CreateTemp(
        XPathEvaluationContext c,
        XPathFileAccess p,
        ReadOnlySpan<XdmSequence> a,
        bool directory
    )
    {
        RequireExtended(p);
        var prefix = Affix(FilePaths.OptionalText(a, 0));
        var suffix = Affix(FilePaths.OptionalText(a, 1));
        var dir = FilePaths.OptionalText(a, 2);
        var parent = FileGuard.Resolve(
            p,
            dir ?? p.WriteRoots[FirstWriteRoot(p)],
            FileAccessKind.Write,
            touchesFileSystem: true
        );
        if (FileGuard.Attributes(parent.Full) is not { } attributes || (attributes & FileAttributes.Directory) == 0)
        {
            throw parent.Reveal(FileErrors.NoDir("The directory does not exist."));
        }

        c.Charge(1);
        if (!c.TryReserveFileWrite(p, 0, 1))
        {
            throw parent.Reveal(FileErrors.Limit("more entries would be created than the limit allows."));
        }

        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var created = FileGuard.Resolve(
                p,
                Path.Combine(parent.Full, prefix + RandomName() + suffix),
                FileAccessKind.Write,
                touchesFileSystem: true
            );
            if (FileGuard.Attributes(created.Full) is not null)
            {
                continue;
            }

            try
            {
                if (directory)
                {
                    _ = Directory.CreateDirectory(created.Full);
                }
                else
                {
                    var root = p.WriteRoots[XPathFileAccess.FindRoot(p.WriteRoots, created.Full)];
                    using var stream = new FileStream(
                        created.Full,
                        FileMode.CreateNew,
                        FileAccess.Write,
                        FileShare.None
                    );
                    HandlePath.Verify(stream, root);
                }
            }
            catch (IOException) when (FileGuard.Attributes(created.Full) is not null)
            {
                continue;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                throw created.Reveal(FileErrors.Io("The temporary entry could not be created."));
            }

            return FilePaths.String(created.Full);
        }

        throw parent.Reveal(FileErrors.Io("A free name for the temporary entry was not found."));
    }

    private static string Affix(string? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        if (value.Length > MaxAffixLength)
        {
            throw FileErrors.Denied("the prefix or suffix is too long.");
        }

        foreach (var character in value)
        {
            if (character is '/' or '\\' or ':' || character < ' ' || character == '\u007f')
            {
                throw FileErrors.Denied("the prefix and the suffix are names, not paths.");
            }
        }

        return value;
    }

    private static string RandomName()
    {
        var octets = new byte[NameLength / 2];
        using var random = RandomNumberGenerator.Create();
        random.GetBytes(octets);
        var name = new StringBuilder(NameLength);
        foreach (var octet in octets)
        {
            _ = name.Append(octet.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        }

        return name.ToString();
    }

    private static int FirstWriteRoot(XPathFileAccess policy) =>
        policy.WriteRoots.Count > 0 ? 0 : throw FileErrors.Denied("the host has granted no write root.");

    // file:temp-dir(): the first write root, which the host chose; the temporary directory of the process is never revealed.
    internal static XdmSequence TempDir(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        RequireExtended(p);
        return FilePaths.String(FilePaths.Directory(p.WriteRoots[FirstWriteRoot(p)]));
    }

    // file:list-roots(): the read roots of the host; a root that can only be written tells nothing, and the drives of the machine are never listed.
    internal static XdmSequence ListRoots(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a)
    {
        RequireExtended(p);
        var items = new List<XdmItem>(p.ReadRoots.Count);
        foreach (var root in p.ReadRoots)
        {
            items.Add(XdmItem.FromString(FilePaths.Directory(root)));
        }

        return XdmSequence.Create([.. items]);
    }

    // ----- file:write and file:append

    internal static XdmSequence Write(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a) =>
        Serialize(c, p, a, append: false);

    internal static XdmSequence Append(XPathEvaluationContext c, XPathFileAccess p, ReadOnlySpan<XdmSequence> a) =>
        Serialize(c, p, a, append: true);

    // file:write($file, $items, $params := {}): the items serialized as fn:serialize does, then the same checks and limits as file:write-text.
    private static XdmSequence Serialize(
        XPathEvaluationContext c,
        XPathFileAccess p,
        ReadOnlySpan<XdmSequence> a,
        bool append
    )
    {
        RequireExtended(p);
        var target = FileWriting.Target(p, a[0]);
        var parameters = SerializationParameters.Read(
            a.Length > 2 ? a[2] : XdmSequence.Empty,
            SerializationProfile.V40
        );
        var text = SerializeFunction.SerializeItems(a[1], parameters, c.Limits);
        if (text.Length > p.MaxWriteBytes)
        {
            throw FileErrors.Limit("the text is larger than the write limit.");
        }

        var name = parameters.EncodingName is null ? null : FileReading.Canonical(parameters.EncodingName);
        var octets = FileReading.Encode(text, name);
        if (parameters.ByteOrderMark)
        {
            // The mark leads a file; an append to a file that has content does not repeat it.
            var preamble = BinaryEncodingPreamble(name);
            if (preamble.Length > 0 && (!append || FileWriting.Size(target) == 0))
            {
                var all = new byte[preamble.Length + octets.Length];
                Buffer.BlockCopy(preamble, 0, all, 0, preamble.Length);
                Buffer.BlockCopy(octets, 0, all, preamble.Length, octets.Length);
                octets = all;
            }
        }

        FileWriting.Store(c, p, target, octets, append);
        return XdmSequence.Empty;
    }

    // The mark of UTF-8 is spelled out: the encoding object of the library is the one without a mark.
    private static byte[] BinaryEncodingPreamble(string? encoding) =>
        encoding is null || string.Equals(encoding, "UTF-8", StringComparison.OrdinalIgnoreCase)
            ? [0xEF, 0xBB, 0xBF]
            : Functions.Binary.BinaryText.Resolve(encoding).GetPreamble();
}
