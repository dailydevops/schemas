namespace NetEvolve.Schemas.Xml.Tests.Integration.Hostile;

using System.Text;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Http;

/// <summary>A resolver that records every request and serves the scripted resources by resolved URI, so a test sees whether the loader asked at all.</summary>
internal sealed class HostileResolver : IResourceResolver, IDisposable
{
    private readonly HttpResourceResolver? _http;
    private readonly IReadOnlyDictionary<string, Func<string>> _resources;

    /// <summary>Initializes a new instance of the <see cref="HostileResolver"/> class.</summary>
    /// <param name="resources">The resources by absolute URI, <see langword="null"/> for none.</param>
    /// <param name="http">The options of the HTTP resolver for every other address, <see langword="null"/> for none.</param>
    public HostileResolver(
        IReadOnlyDictionary<string, Func<string>>? resources,
        HttpResourceResolverOptions? http = null
    )
    {
        _resources = resources ?? new Dictionary<string, Func<string>>(StringComparer.Ordinal);
        _http = http is null ? null : new HttpResourceResolver(http);
    }

    /// <summary>Gets the number of requests that ended with a document.</summary>
    public int Loads { get; private set; }

    /// <summary>Gets the references of the requests received, in order.</summary>
    public List<string> Requests { get; } = [];

    /// <inheritdoc />
    public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = request.ResolvedUri ?? request.Reference;
        Requests.Add(key);

        if (_resources.TryGetValue(key, out var build))
        {
            Loads++;
            return ResourceResult.Found(new UTF8Encoding(false).GetBytes(build()), request.ResolvedUri);
        }

        if (_http is null)
        {
            return ResourceResult.NotFound("The corpus has no such resource.");
        }

        var result = _http.Resolve(in request, cancellationToken);
        if (result.Status == ResourceStatus.Found)
        {
            Loads++;
        }

        return result;
    }

    /// <inheritdoc />
    public void Dispose() => _http?.Dispose();
}
