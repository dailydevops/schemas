namespace NetEvolve.Schemas.Tests.Unit.Resources.Async;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;

internal sealed class AsyncResourceResolverTests
{
    private static readonly ResourceRequest Request = new(
        ResourceKind.SchemaDocument,
        "a.xsd",
        "file:///base/",
        "file:///base/a.xsd"
    );

    [Test]
    public async Task ToAsyncResolver_DenyAll_Denies(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var resolver = DenyAllResourceResolver.Instance.ToAsyncResolver();

        using var result = await resolver.ResolveAsync(Request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(result.Message).Contains("NES0100");
    }

    [Test]
    public async Task ToAsyncResolver_Synchronous_DelegatesAndCompletesSynchronously(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var inner = new FixedResolver(ResourceResult.Found(new byte[] { 1, 2 }, "file:///base/a.xsd"));

        var pending = inner.ToAsyncResolver().ResolveAsync(Request, cancellationToken);

        await Assert.That(pending.IsCompletedSuccessfully).IsTrue();
        using var result = await pending;
        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
        await Assert.That(result.Content.Length).IsEqualTo(2);
        await Assert.That(inner.Calls).IsEqualTo(1);
        await Assert.That(inner.Seen.Reference).IsEqualTo("a.xsd");
    }

    [Test]
    public async Task ToAsyncResolver_CanceledToken_ReturnsCanceledTaskWithoutCallingInner(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var inner = new FixedResolver(ResourceResult.Denied());
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        var pending = inner.ToAsyncResolver().ResolveAsync(Request, source.Token);

        await Assert.That(pending.IsCanceled).IsTrue();
        await Assert.That(inner.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task ToAsyncResolver_ResolverThatIsAlsoAsync_ReturnsSameInstance(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var both = new BothResolver();

        var adapted = both.ToAsyncResolver();

        await Assert.That(adapted).IsSameReferenceAs(both);
    }

    [Test]
    public async Task ToAsyncResolver_Null_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(() => ResourceResolverAsyncExtensions.ToAsyncResolver(null!)).Throws<ArgumentNullException>();
    }

    private sealed class BothResolver : IResourceResolver, IAsyncResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ResourceResult.Denied();
        }

        public ValueTask<ResourceResult> ResolveAsync(ResourceRequest request, CancellationToken cancellationToken) =>
            new(ResourceResult.Denied());
    }

    private sealed class FixedResolver(ResourceResult result) : IResourceResolver
    {
        public int Calls { get; private set; }

        public ResourceRequest Seen { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            Seen = request;
            return result;
        }
    }
}
