namespace NetEvolve.Schemas.Resources;

using System.Collections.Generic;
using System.Threading;

/// <summary>
/// An <see cref="IResourceResolver"/> that can also list the members of a collection, the seam behind <c>fn:collection</c> and
/// <c>fn:uri-collection</c>. A resolver that does not implement it serves no collection. Deny by default.
/// </summary>
public interface ICollectionResourceResolver : IResourceResolver
{
    /// <summary>Lists a collection. Must be thread-safe when the validator is shared and never throws for a refusal.</summary>
    /// <param name="request">The request; <see cref="ResourceRequest.ResolvedUri"/> is the absolute URI of the collection.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The absolute URIs of the members in order, or <see langword="null"/> when the collection is denied or unknown.</returns>
    IReadOnlyList<string>? ResolveCollection(in ResourceRequest request, CancellationToken cancellationToken);
}
