namespace NetEvolve.Schemas.Resources.FileSystem;

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.Resources.Default;

/// <summary>Serves resources from one root directory and refuses everything outside it.</summary>
/// <remarks>
/// <para>
/// The reference is resolved against the base URI (the root directory when there is none) and must end up as a
/// <see langword="file"/> URI without query and with an empty or <c>localhost</c> authority, below the root. Every decoded path
/// segment must be a plain name: no <c>.</c>, <c>..</c>, empty segment, separator, control character or colon.
/// A symbolic link or junction below the root is served only when its final target is below the root as well.
/// </para>
/// <para>
/// Limitations: the file system can change between the check and the open (time of check to time of use); case
/// sensitivity follows the host (ordinal-ignore-case on Windows, ordinal elsewhere); a name with a colon is refused on
/// every platform; a reparse point whose target cannot be determined, and every link on a runtime without the link
/// target API, is refused; the root directory itself is trusted and never checked for links.
/// </para>
/// </remarks>
public sealed class SandboxedFileSystemResourceResolver : ICollectionResourceResolver
{
#if !NET6_0_OR_GREATER
    private static readonly MethodInfo? ResolveLinkTargetMethod = typeof(FileSystemInfo).GetMethod(
        "ResolveLinkTarget",
        [typeof(bool)]
    );
#endif

    // The number of links that are followed while the directories of a link target are probed.
    private const int MaxLinkHops = 16;

    private static readonly bool IsWindows = Path.DirectorySeparatorChar == '\\';
    private static readonly StringComparison Comparison = IsWindows
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

#if NETCOREAPP2_1_OR_GREATER || NETSTANDARD2_1_OR_GREATER
    // A case-insensitive mount on a host that defaults to case-sensitive matching (macOS, a mounted volume) still reports the stored name.
    private static readonly EnumerationOptions CaseInsensitive = new()
    {
        MatchCasing = MatchCasing.CaseInsensitive,
        AttributesToSkip = 0,
    };
#endif

    private readonly string _root;
    private readonly string _rootPrefix;
    private readonly string _rootUri;
    private readonly string[] _rootSegments;
    private readonly bool _allowDirectoryEnumeration;

    /// <summary>Initializes a new instance of the <see cref="SandboxedFileSystemResourceResolver"/> class; directories are not listed.</summary>
    /// <param name="rootDirectory">The root directory; relative paths are resolved against the current directory once.</param>
    public SandboxedFileSystemResourceResolver(string rootDirectory)
        : this(rootDirectory, allowDirectoryEnumeration: false) { }

    /// <summary>Initializes a new instance of the <see cref="SandboxedFileSystemResourceResolver"/> class.</summary>
    /// <param name="rootDirectory">The root directory; relative paths are resolved against the current directory once.</param>
    /// <param name="allowDirectoryEnumeration">
    /// <see langword="true"/> to serve a directory below the root as a collection of its direct files
    /// (<see cref="ResolveCollection"/>); <see langword="false"/> denies every collection.
    /// </param>
    public SandboxedFileSystemResourceResolver(string rootDirectory, bool allowDirectoryEnumeration)
    {
        _allowDirectoryEnumeration = allowDirectoryEnumeration;

        ArgumentNullException.ThrowIfNullOrWhiteSpace(rootDirectory);

        _root = Path.GetFullPath(rootDirectory);
        var separators = new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
        _rootPrefix = _root.TrimEnd(separators) + Path.DirectorySeparatorChar;

        var uniform = IsWindows ? _root.Replace('\\', '/') : _root;
        var trimmed = uniform.TrimEnd('/');
        _rootSegments = trimmed.Length == 0 ? [] : trimmed.Substring(trimmed[0] == '/' ? 1 : 0).Split('/');

        var uri = new StringBuilder("file:///");
        foreach (var segment in _rootSegments)
        {
            _ = uri.Append(FileUriPath.Encode(segment)).Append('/');
        }

        _rootUri = uri.ToString();
    }

    /// <inheritdoc />
    public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var uri = request.ResolvedUri ?? UriReference.Resolve(request.Reference, BaseOrRoot(in request)).Uri;
        if (uri is null)
        {
            return Deny(in request, "the reference is invalid");
        }

        if (!FileUriPath.TryParse(uri, out var segments))
        {
            return Deny(in request, "only plain local file URIs are served");
        }

        var reason = TryMap(segments, out var path, out var exists);
        if (reason is not null)
        {
            return Deny(in request, reason);
        }

        var full = Path.GetFullPath(path);
        if (full.Length <= _rootPrefix.Length || !full.StartsWith(_rootPrefix, Comparison))
        {
            return Deny(in request, "the path is not below the root directory");
        }

        var hash = uri.AsSpan().IndexOf('#');
        var systemId = hash < 0 ? uri : uri.Substring(0, hash);
        if (exists && Canonicalize(segments, ref path))
        {
            systemId = BuildSystemId(_rootUri, _rootSegments.Length, segments);
        }

        full = Path.GetFullPath(path);
        if (!exists || !File.Exists(full))
        {
            return ResourceResult.NotFound(
                $"{CoreDiagnosticCodes.ResourceNotFound}: {request.Kind} resource '{systemId}' does not exist inside the root directory."
            );
        }

        try
        {
            return ResourceResult.Found(
                new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan),
                systemId
            );
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Deny(in request, "the file could not be opened");
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Enabled by the constructor flag only. A <see langword="file"/> URI that names a directory strictly below the root yields the
    /// URIs of its direct files, ordinal-sorted; subdirectories are not entered and a link that leaves the root is skipped.
    /// Anything else gives <see langword="null"/>.
    /// </remarks>
    public IReadOnlyList<string>? ResolveCollection(in ResourceRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_allowDirectoryEnumeration)
        {
            return null;
        }

        var uri = request.ResolvedUri ?? UriReference.Resolve(request.Reference, BaseOrRoot(in request)).Uri;
        if (uri is null || !FileUriPath.TryParse(uri, out var segments))
        {
            return null;
        }

        if (segments.Length > 0 && segments[segments.Length - 1].Length == 0)
        {
            Array.Resize(ref segments, segments.Length - 1);
        }

        if (TryMap(segments, out var path, out var exists) is not null || !exists)
        {
            return null;
        }

        var full = Path.GetFullPath(path);
        if (full.Length <= _rootPrefix.Length || !full.StartsWith(_rootPrefix, Comparison) || !Directory.Exists(full))
        {
            return null;
        }

        _ = Canonicalize(segments, ref path);
        var names = new List<string>();
        try
        {
            foreach (var file in Directory.EnumerateFiles(full))
            {
                if (Probe(file) == PathState.Inside)
                {
                    names.Add(Path.GetFileName(file));
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        names.Sort(StringComparer.Ordinal);
        var members = new string[names.Count];
        var child = new string[segments.Length + 1];
        Array.Copy(segments, child, segments.Length);
        for (var i = 0; i < members.Length; i++)
        {
            child[segments.Length] = names[i];
            members[i] = BuildSystemId(_rootUri, _rootSegments.Length, child);
        }

        return members;
    }

    private string BaseOrRoot(in ResourceRequest request) =>
        string.IsNullOrEmpty(request.BaseUri) ? _rootUri : request.BaseUri!;

    /// <summary>Maps the segments below the root to a path; returns the refusal reason, or <see langword="null"/>.</summary>
    private string? TryMap(string[] segments, out string path, out bool exists)
    {
        path = _root;
        exists = true;
        if (segments.Length <= _rootSegments.Length)
        {
            return "the URI is not below the root directory";
        }

        for (var i = 0; i < _rootSegments.Length; i++)
        {
            if (!string.Equals(segments[i], _rootSegments[i], Comparison))
            {
                return "the URI is not below the root directory";
            }
        }

        for (var i = _rootSegments.Length; i < segments.Length; i++)
        {
            var segment = segments[i];
            if (segment.Length == 0 || segment is "." or ".." || segment.AsSpan().IndexOf(':') >= 0)
            {
                return "a path segment is not a plain name";
            }

            if (TrySkipInvalidSegment(segment, IsWindows, ref path, ref exists))
            {
                continue;
            }

            path = Path.Combine(path, segment);
            var state = exists ? Probe(path) : PathState.Missing;
            if (state == PathState.Escapes)
            {
                return "a link leaves the root directory";
            }

            exists = state == PathState.Inside;
        }

        return null;
    }

    /// <summary>
    /// Replaces every segment below the root by the name stored on disk, so one file has one system id on a case-insensitive
    /// file system (#1129); returns <see langword="true"/> when a segment changed.
    /// </summary>
    private bool Canonicalize(string[] segments, ref string path)
    {
        var current = _root;
        var changed = false;
        for (var i = _rootSegments.Length; i < segments.Length; i++)
        {
            var segment = segments[i];
            if (segment.AsSpan().IndexOfAny('*', '?') < 0)
            {
                var match = StoredNameIn(current, segment);

                segments[i] = match ?? segment;
                changed |= match is not null;
            }

            current = Path.Combine(current, segments[i]);
        }

        path = current;
        return changed;
    }

    /// <summary>Returns the stored name in <paramref name="directory"/> that differs from <paramref name="segment"/> only in letter case, or <see langword="null"/>.</summary>
    internal static string? StoredNameIn(string directory, string segment)
    {
#if NETCOREAPP2_1_OR_GREATER || NETSTANDARD2_1_OR_GREATER
        var entries = Directory.EnumerateFileSystemEntries(directory, segment, CaseInsensitive);
#else
        var entries = Directory.EnumerateFileSystemEntries(directory);
#endif
        return StoredName(entries, segment);
    }

    /// <summary>Returns whether <paramref name="segment"/> holds a character that makes the Windows path APIs of .NET Framework throw.</summary>
    internal static bool HasInvalidPathChar(string segment, bool isWindows) => isWindows && ContainsAny(segment);

    private static bool ContainsAny(string segment)
    {
        foreach (var c in segment)
        {
            if (c is '"' or '<' or '>' or '|' or '*' or '?')
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Replaces a segment with an invalid path character by a placeholder: such a name cannot exist, and .NET Framework throws
    /// when it is combined into a path. Returns <see langword="true"/> when the segment was replaced.
    /// </summary>
    internal static bool TrySkipInvalidSegment(string segment, bool isWindows, ref string path, ref bool exists)
    {
        if (!HasInvalidPathChar(segment, isWindows))
        {
            return false;
        }

        exists = false;
        path = Path.Combine(path, "_");
        return true;
    }

    /// <summary>Returns the stored file name (last path segment of an entry) that differs from <paramref name="segment"/> only in letter case, or <see langword="null"/> when the exact name is stored or no name matches.</summary>
    internal static string? StoredName(IEnumerable<string> entries, string segment)
    {
        string? match = null;
        foreach (var entry in entries)
        {
            var actual = Path.GetFileName(entry);
            if (string.Equals(actual, segment, StringComparison.Ordinal))
            {
                return null;
            }

            if (match is null && string.Equals(actual, segment, StringComparison.OrdinalIgnoreCase))
            {
                match = actual;
            }
        }

        return match;
    }

    /// <summary>Builds the system id of the segments below the first <paramref name="skip"/> root segments.</summary>
    internal static string BuildSystemId(string rootUri, int skip, string[] segments)
    {
        var id = new StringBuilder(rootUri);
        for (var i = skip; i < segments.Length; i++)
        {
            _ = id.Append(i > skip ? "/" : string.Empty).Append(FileUriPath.Encode(segments[i]));
        }

        return id.ToString();
    }

    private static ResourceResult Deny(in ResourceRequest request, string reason) =>
        ResourceResult.Denied(
            $"{CoreDiagnosticCodes.ResourceDenied}: {request.Kind} resource '{request.ResolvedUri ?? request.Reference}' was denied: {reason} (base URI '{request.BaseUri ?? "(none)"}')."
        );

    private PathState Probe(string path)
    {
        FileSystemInfo info = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);
        if (!info.Exists)
        {
            return PathState.Missing;
        }

        if ((info.Attributes & FileAttributes.ReparsePoint) != FileAttributes.ReparsePoint)
        {
            return PathState.Inside;
        }

        return StaysInside(LinkTarget(info), MaxLinkHops) ? PathState.Inside : PathState.Escapes;
    }

    // The final target of a link is below the root as text, but on Unix the link target API resolves only the last component: a link among
    // the directories between the root and the target is probed as well, each with its own final target.
    private bool StaysInside(string? target, int hops)
    {
        if (target is null)
        {
            return false;
        }

        var full = Path.GetFullPath(target);
        if (!full.StartsWith(_rootPrefix, Comparison))
        {
            return false;
        }

        var current = _root;
        var names = full.Substring(_rootPrefix.Length)
            .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        for (var i = 0; i < names.Length - 1; i++)
        {
            current = Path.Combine(current, names[i]);
            var directory = new DirectoryInfo(current);
            if (
                !directory.Exists
                || (directory.Attributes & FileAttributes.ReparsePoint) != FileAttributes.ReparsePoint
            )
            {
                continue;
            }

            if (hops <= 0 || !StaysInside(LinkTarget(directory), hops - 1))
            {
                return false;
            }
        }

        return true;
    }

    private static string? LinkTarget(FileSystemInfo info)
    {
        try
        {
#if NET6_0_OR_GREATER
            return info.ResolveLinkTarget(returnFinalTarget: true)?.FullName;
#else
            return (ResolveLinkTargetMethod?.Invoke(info, [true]) as FileSystemInfo)?.FullName;
#endif
        }
        catch (Exception e) when (e is IOException or TargetInvocationException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private enum PathState
    {
        Missing,
        Inside,
        Escapes,
    }
}
