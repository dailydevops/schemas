namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;

/// <summary>
/// Serves the sources and the resources of a case environment to <c>fn:doc</c>, <c>fn:doc-available</c>, and the
/// <c>fn:unparsed-text</c> family by their <c>uri</c>; a relative <c>uri</c> is resolved against the static base URI of the
/// environment. Every other URI is not found, so the call raises <c>FODC0002</c> or <c>FOUT1170</c> as it does without a resolver.
/// </summary>
internal sealed class Qt3SourceResolver : IXPathResourceResolver
{
    private readonly Dictionary<string, string> _files = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="Qt3SourceResolver"/> class.</summary>
    /// <param name="sources">The sources of the environment; those without a <c>uri</c> are not served.</param>
    /// <param name="resources">The resources of the environment.</param>
    /// <param name="staticBaseUri">The static base URI of the environment, or <see langword="null"/>.</param>
    public Qt3SourceResolver(IEnumerable<Qt3Source> sources, IEnumerable<Qt3Resource> resources, string? staticBaseUri)
    {
        var baseUri =
            staticBaseUri is not null && Uri.TryCreate(staticBaseUri, UriKind.Absolute, out var parsed) ? parsed : null;
        foreach (var source in sources)
        {
            if (source.Uri is not null)
            {
                Add(source.Uri, source.File, baseUri);
            }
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
        if (!_files.TryGetValue(key, out var file) && !_files.TryGetValue(request.Reference, out file))
        {
            return ResourceResult.NotFound("not a source or a resource of the environment");
        }

        return ResourceResult.Found(File.ReadAllBytes(file), key);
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
