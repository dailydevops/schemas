namespace NetEvolve.Schemas.Resources;

using System;
using System.Threading;
using System.Threading.Tasks;

/// <summary>Composes synchronous and asynchronous resource resolvers.</summary>
public static class ResourceResolverAsyncExtensions
{
    /// <summary>Lifts a synchronous resolver to <see cref="IAsyncResourceResolver"/>.</summary>
    /// <param name="resolver">The synchronous resolver.</param>
    /// <returns>
    /// <paramref name="resolver"/> itself when it already implements <see cref="IAsyncResourceResolver"/>; otherwise an adapter that
    /// calls <see cref="IResourceResolver.Resolve"/> inline and completes synchronously. A canceled token yields a canceled task
    /// without calling the resolver.
    /// </returns>
    public static IAsyncResourceResolver ToAsyncResolver(this IResourceResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);

        return resolver as IAsyncResourceResolver ?? new SynchronousAdapter(resolver);
    }

    private sealed class SynchronousAdapter(IResourceResolver inner) : IAsyncResourceResolver
    {
        public ValueTask<ResourceResult> ResolveAsync(ResourceRequest request, CancellationToken cancellationToken) =>
            cancellationToken.IsCancellationRequested
                ? new(Task.FromCanceled<ResourceResult>(cancellationToken))
                : new(inner.Resolve(in request, cancellationToken));
    }
}
