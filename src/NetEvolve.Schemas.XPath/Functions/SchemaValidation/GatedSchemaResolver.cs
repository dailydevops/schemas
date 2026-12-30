namespace NetEvolve.Schemas.XPath.Functions.SchemaValidation;

using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Resources;

/// <summary>
/// The resolver that <c>fn:xsd-validator</c> hands to the schema assembly: it counts every request against the resource limit of the context, serves
/// the schema locations that the options name explicitly in any case, and serves every other request (the documents that <c>xs:include</c> and
/// <c>xs:import</c> refer to, and the schema location hints) only with <c>trust-external</c>. The resolver of the context can still refuse.
/// </summary>
internal sealed class GatedSchemaResolver : IResourceResolver
{
    private readonly IResourceResolver? _inner;
    private readonly bool _trustExternal;
    private readonly HashSet<string> _explicit;
    private readonly int _limit;
    private int _count;

    /// <summary>Initializes a new instance of the <see cref="GatedSchemaResolver"/> class.</summary>
    /// <param name="inner">The resolver of the context, <see langword="null"/> for none.</param>
    /// <param name="trustExternal">The option <c>trust-external</c>.</param>
    /// <param name="explicitLocations">The absolute references of the option <c>schema-location</c>.</param>
    /// <param name="limit">The number of requests that are served at most.</param>
    internal GatedSchemaResolver(
        IResourceResolver? inner,
        bool trustExternal,
        IEnumerable<string> explicitLocations,
        int limit
    )
    {
        _inner = inner;
        _trustExternal = trustExternal;
        _explicit = new HashSet<string>(explicitLocations, System.StringComparer.Ordinal);
        _limit = limit;
    }

    /// <inheritdoc />
    public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_inner is null)
        {
            return ResourceResult.Denied("The context has no resource resolver.");
        }

        var allowed =
            _trustExternal
            || _explicit.Contains(request.Reference)
            || (request.ResolvedUri is { } resolved && _explicit.Contains(resolved));
        if (!allowed)
        {
            return ResourceResult.Denied("External resources need the option trust-external.");
        }

        if (Interlocked.Increment(ref _count) > _limit)
        {
            return ResourceResult.Denied("The limit of external resources is reached.");
        }

        return _inner.Resolve(in request, cancellationToken);
    }
}
