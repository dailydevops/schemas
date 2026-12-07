namespace NetEvolve.Schemas.Resources;

using System.Threading;

/// <summary>Resolves external resources. Deny by default.</summary>
/// <remarks>When <see cref="ResourceRequest.ResolvedUri"/> is set it is the authoritative absolute identifier; <see cref="ResourceRequest.Reference"/> and <see cref="ResourceRequest.BaseUri"/> are informational. The <see cref="ResourceResult.SystemId"/> of a found result is the final URI after redirects.</remarks>
public interface IResourceResolver
{
    /// <summary>Resolves a resource. Must be thread-safe when the validator is shared and never throws for a refusal.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The result.</returns>
    ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken);
}
