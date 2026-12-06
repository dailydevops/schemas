namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;

/// <summary>
/// Hands external general entities to the inner resolver and serves an empty text for the external subset and the external
/// parameter entities, so a document type declaration with a system identifier reads as it does without external access.
/// </summary>
internal sealed class GeneralEntityOnlyResolver(IResourceResolver inner) : IResourceResolver
{
    /// <inheritdoc />
    public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
        request.Kind == ResourceKind.ExternalEntity
            ? inner.Resolve(in request, cancellationToken)
            : ResourceResult.Found(ReadOnlyMemory<byte>.Empty, request.ResolvedUri);
}
