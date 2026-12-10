namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;

/// <summary>
/// Serves the sources and the resources of a case environment to <c>fn:doc</c>, <c>fn:doc-available</c>, and the
/// <c>fn:unparsed-text</c> family by their <c>uri</c>; a relative <c>uri</c> is resolved against the static base URI of the
/// environment. Every other URI is not found, so the call raises <c>FODC0002</c> or <c>FOUT1170</c> as it does without a resolver.
/// </summary>
internal sealed class Qt3SourceResolver : IXPathResourceResolver, ICollectionResourceResolver
{
    private readonly Dictionary<string, string> _files = new(StringComparer.Ordinal);
    private readonly string? _directoryRoot;
    private readonly bool _serveFiles;

    /// <summary>Initializes a new instance of the <see cref="Qt3SourceResolver"/> class.</summary>
    /// <param name="sources">The sources of the environment; one without a <c>uri</c> is served under its file URI.</param>
    /// <param name="resources">The resources of the environment.</param>
    /// <param name="staticBaseUri">The static base URI of the environment, or <see langword="null"/>.</param>
    /// <param name="directoryRoot">The directory below which a directory URI is served as a collection of its files, or <see langword="null"/> for none.</param>
    /// <param name="serveFiles"><see langword="true"/> to serve any <see langword="file"/> URI below <paramref name="directoryRoot"/> as a resource.</param>
    public Qt3SourceResolver(
        IEnumerable<Qt3Source> sources,
        IEnumerable<Qt3Resource> resources,
        string? staticBaseUri,
        string? directoryRoot = null,
        bool serveFiles = false
    )
    {
        _serveFiles = serveFiles;
        _directoryRoot = directoryRoot is null ? null : Path.GetFullPath(directoryRoot);
        var baseUri =
            staticBaseUri is not null && Uri.TryCreate(staticBaseUri, UriKind.Absolute, out var parsed) ? parsed : null;
        foreach (var source in sources)
        {
            Add(source.DocumentUri, source.File, baseUri);
        }
        foreach (var resource in resources)
        {
            Add(resource.Uri, resource.File, baseUri);
        }
    }

    /// <inheritdoc />
    public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = request.ResolvedUri ?? request.Reference;
        if (
            !_files.TryGetValue(key, out var file)
            && !_files.TryGetValue(request.Reference, out file)
            && !TryFindBelowRoot(key, out file)
        )
        {
            if (TryFileBelowRoot(key) is { } below)
            {
                return ResourceResult.Found(File.ReadAllBytes(below), key);
            }

            return ResourceResult.NotFound("not a source or a resource of the environment");
        }

        return ResourceResult.Found(File.ReadAllBytes(file), key);
    }

    /// <inheritdoc />
    /// <remarks>Only a <see langword="file"/> URI of a directory below the root is served: its <c>*.xml</c> files in ordinal order.</remarks>
    public IReadOnlyList<string>? ResolveCollection(in ResourceRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (
            _directoryRoot is null
            || request.ResolvedUri is not { } resolved
            || !Uri.TryCreate(resolved, UriKind.Absolute, out var uri)
            || !uri.IsFile
        )
        {
            return null;
        }

        var directory = Path.GetFullPath(uri.LocalPath);
        var root = Path.TrimEndingDirectorySeparator(_directoryRoot);
        if (
            !Directory.Exists(directory)
            || !directory.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(
                    Path.TrimEndingDirectorySeparator(directory),
                    root,
                    StringComparison.OrdinalIgnoreCase
                )
        )
        {
            return null;
        }

        var files = Directory.GetFiles(directory, "*.xml");
        Array.Sort(files, StringComparer.Ordinal);
        var members = new List<string>(files.Length);
        foreach (var file in files)
        {
            var memberUri = new Uri(file).AbsoluteUri;
            _files[memberUri] = file;
            members.Add(memberUri);
        }
        return members;
    }

    private string? TryFileBelowRoot(string uri)
    {
        if (
            !_serveFiles
            || _directoryRoot is null
            || !Uri.TryCreate(uri, UriKind.Absolute, out var parsed)
            || !parsed.IsFile
        )
        {
            return null;
        }

        var file = Path.GetFullPath(parsed.LocalPath);
        var root = Path.TrimEndingDirectorySeparator(_directoryRoot) + Path.DirectorySeparatorChar;
        return file.StartsWith(root, StringComparison.Ordinal) && File.Exists(file) ? file : null;
    }

    // A file below the root is served as well, so that a stylesheet of the test set can be loaded by its file URI.
    private bool TryFindBelowRoot(string uri, out string file)
    {
        file = string.Empty;
        if (_directoryRoot is null || !Uri.TryCreate(uri, UriKind.Absolute, out var parsed) || !parsed.IsFile)
        {
            return false;
        }

        var path = Path.GetFullPath(parsed.LocalPath);
        if (
            !path.StartsWith(
                Path.TrimEndingDirectorySeparator(_directoryRoot) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase
            ) || !File.Exists(path)
        )
        {
            return false;
        }

        file = path;
        return true;
    }

    private void Add(string uri, string file, Uri? baseUri)
    {
        _files[uri] = file;
        if (
            baseUri is not null
            && !Uri.TryCreate(uri, UriKind.Absolute, out _)
            && Uri.TryCreate(baseUri, uri, out var resolved)
        )
        {
            _files[resolved.AbsoluteUri] = file;
        }
    }
}
