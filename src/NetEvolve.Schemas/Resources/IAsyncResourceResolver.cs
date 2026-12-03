namespace NetEvolve.Schemas.Resources;

using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The asynchronous counterpart of <see cref="IResourceResolver"/>, for a resolver that performs network or database I/O.
/// Deny by default.
/// </summary>
/// <remarks>
/// The synchronous validation core never awaits a resolver; it accepts only <see cref="IResourceResolver"/>, so no
/// sync-over-async happens inside the library. An asynchronous resolver is used by an async entry point or by a caller that
/// fetches resources ahead of validation. A synchronous resolver is lifted with
/// <see cref="ResourceResolverAsyncExtensions.ToAsyncResolver(IResourceResolver)"/>.
/// </remarks>
public interface IAsyncResourceResolver
{
    /// <summary>Resolves a resource. Must be thread-safe when the validator is shared and never throws for a refusal.</summary>
    /// <param name="request">The request, passed by value because an asynchronous method cannot take an <see langword="in"/> parameter.</param>
    /// <param name="cancellationToken">The caller's cancellation token. Cancellation surfaces as a canceled task, never as a denial.</param>
    /// <returns>The result; ownership of its stream passes to the caller.</returns>
    ValueTask<ResourceResult> ResolveAsync(ResourceRequest request, CancellationToken cancellationToken);
}
