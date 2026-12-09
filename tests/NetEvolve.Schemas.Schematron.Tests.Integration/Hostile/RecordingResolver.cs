namespace NetEvolve.Schemas.Schematron.Tests.Integration.Hostile;

using System.Collections.Concurrent;
using System.Text;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Http;

/// <summary>
/// A resolver over an in-memory map that records every request and every successful load. It never touches the file system or the network,
/// so a request for an address outside the map ends as <see cref="ResourceStatus.Denied"/>.
/// </summary>
internal sealed class RecordingResolver : IResourceResolver, IDisposable
{
    private readonly HttpResourceResolver? _http;
    private readonly IReadOnlyDictionary<string, string> _documents;
    private readonly ConcurrentQueue<string> _requests = new();
    private int _loads;

    /// <summary>Initializes a new instance of the <see cref="RecordingResolver"/> class.</summary>
    /// <param name="documents">The documents by absolute URI.</param>
    /// <param name="http">The options of the HTTP resolver for every other address, <see langword="null"/> to deny it.</param>
    public RecordingResolver(IReadOnlyDictionary<string, string> documents, HttpResourceResolverOptions? http = null)
    {
        ArgumentNullException.ThrowIfNull(documents);
        _documents = documents;
        _http = http is null ? null : new HttpResourceResolver(http);
    }

    /// <summary>Gets the address of every request, in arrival order.</summary>
    public IReadOnlyCollection<string> Requests => _requests;

    /// <summary>Gets the number of requests that ended with a document.</summary>
    public int SuccessfulLoads => Volatile.Read(ref _loads);

    public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var address = request.ResolvedUri ?? request.Reference;
        _requests.Enqueue(address);
        if (request.ResolvedUri is not null && _documents.TryGetValue(request.ResolvedUri, out var text))
        {
            _ = Interlocked.Increment(ref _loads);
            return ResourceResult.Found(new MemoryStream(Encoding.UTF8.GetBytes(text)), request.ResolvedUri);
        }

        if (_http is null)
        {
            return ResourceResult.Denied($"Hostile corpus: '{address}' is not part of the map.");
        }

        var result = _http.Resolve(in request, cancellationToken);
        if (result.Status == ResourceStatus.Found)
        {
            _ = Interlocked.Increment(ref _loads);
        }

        return result;
    }

    /// <inheritdoc />
    public void Dispose() => _http?.Dispose();
}
