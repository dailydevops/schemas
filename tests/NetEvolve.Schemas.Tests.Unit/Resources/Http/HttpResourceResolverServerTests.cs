#pragma warning disable CA2025 // The listener is closed only after the server task has been awaited.

namespace NetEvolve.Schemas.Tests.Unit.Resources.Http;

using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Http;

/// <summary>Runs the public resolver against a local test server on the loopback interface.</summary>
internal sealed class HttpResourceResolverServerTests
{
    private static HttpResourceResolverOptions Loopback() =>
        HttpResourceResolverOptions
            .Default.WithAllowedSchemes("http")
            .WithAllowedHosts("127.0.0.1")
            .WithAllowPrivateAddresses(true)
            .WithTimeout(TimeSpan.FromSeconds(5));

    private const int MaxStartAttempts = 10;

    /// <summary>
    /// Picks a free loopback port and registers the listener for it. A different process or test can claim the
    /// port between the probe and the registration, so a registration conflict retries with a new port.
    /// </summary>
    private static (HttpListener Listener, int Port) StartListener()
    {
        for (var attempt = 1; ; attempt++)
        {
            int port;
            using (var probe = new TcpListener(IPAddress.Loopback, 0))
            {
                probe.Start();
                port = ((IPEndPoint)probe.LocalEndpoint).Port;
            }

            var listener = new HttpListener();
            listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            try
            {
                listener.Start();
                return (listener, port);
            }
            catch (HttpListenerException) when (attempt < MaxStartAttempts)
            {
                listener.Close();
            }
        }
    }

    private static async Task Serve(
        HttpListener listener,
        Func<HttpListenerContext, Task> respond,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();

        try
        {
            var context = await listener.GetContextAsync().WaitAsync(token);
            await respond(context);
            context.Response.Close();
        }
        catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or OperationCanceledException)
        {
            // The test ended before a request arrived.
        }
    }

    private static async Task<ResourceResult> ResolveAgainst(
        HttpResourceResolverOptions options,
        HttpListener listener,
        int port,
        Func<HttpListenerContext, Task> respond,
        string path,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var server = Serve(listener, respond, cancellationToken);
        try
        {
            using var resolver = new HttpResourceResolver(options);
            var request = new ResourceRequest(
                ResourceKind.SchemaDocument,
                $"http://127.0.0.1:{port}{path}",
                null,
                null
            );

            return await Task.Run(() => resolver.Resolve(in request, cancellationToken), cancellationToken);
        }
        finally
        {
            listener.Stop();
            await server;
            listener.Close();
        }
    }

    [Test]
    public async Task Resolve_AllowedLoopbackHost_FetchesTheDocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (listener, port) = StartListener();

        using var result = await ResolveAgainst(
            Loopback(),
            listener,
            port,
            async c => await c.Response.OutputStream.WriteAsync("<a/>"u8.ToArray(), cancellationToken),
            "/a.xml",
            cancellationToken
        );

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
        await Assert.That(result.Content.Length).IsEqualTo(4);
        await Assert.That(result.SystemId).IsEqualTo($"http://127.0.0.1:{port}/a.xml");
    }

    [Test]
    public async Task Resolve_LoopbackWithoutOptIn_IsDenied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (listener, port) = StartListener();
        var strict = Loopback().WithAllowPrivateAddresses(false);

        using var result = await ResolveAgainst(
            strict,
            listener,
            port,
            _ => Task.CompletedTask,
            "/a.xml",
            cancellationToken
        );

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
    }

    [Test]
    public async Task Resolve_RedirectToUnlistedHost_IsDenied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (listener, port) = StartListener();

        using var result = await ResolveAgainst(
            Loopback(),
            listener,
            port,
            c =>
            {
                c.Response.StatusCode = 302;
                c.Response.RedirectLocation = "http://localhost:1/other.xml";
                return Task.CompletedTask;
            },
            "/a.xml",
            cancellationToken
        );

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
    }

    [Test]
    public async Task Resolve_RedirectWithinTheAllowList_IsFollowed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (listener, port) = StartListener();
        var served = Task.Run(
            async () =>
            {
                for (var i = 0; i < 2; i++)
                {
                    var c = await listener.GetContextAsync().WaitAsync(cancellationToken);
                    if (c.Request.Url!.AbsolutePath == "/old.xml")
                    {
                        c.Response.StatusCode = 301;
                        c.Response.RedirectLocation = "/new.xml";
                    }
                    else
                    {
                        await c.Response.OutputStream.WriteAsync("<n/>"u8.ToArray(), cancellationToken);
                    }

                    c.Response.Close();
                }
            },
            cancellationToken
        );
        using var resolver = new HttpResourceResolver(Loopback());
        var request = new ResourceRequest(ResourceKind.SchemaDocument, $"http://127.0.0.1:{port}/old.xml", null, null);

        using var result = await Task.Run(() => resolver.Resolve(in request, cancellationToken), cancellationToken);
        await served;
        listener.Close();

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
        await Assert.That(result.SystemId).IsEqualTo($"http://127.0.0.1:{port}/new.xml");
    }

    [Test]
    public async Task Resolve_OversizeResponse_FailsWithTheSizeDiagnostic(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (listener, port) = StartListener();

        using var result = await ResolveAgainst(
            Loopback().WithMaxResponseBytes(100),
            listener,
            port,
            async c => await c.Response.OutputStream.WriteAsync(new byte[10_000], cancellationToken),
            "/big.xml",
            cancellationToken
        );

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(result.Message).Contains("NES0007");
    }

    [Test]
    public async Task Resolve_SlowServer_FailsWithTheTimeLimit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (listener, port) = StartListener();

        using var result = await ResolveAgainst(
            Loopback().WithTimeout(TimeSpan.FromMilliseconds(300)),
            listener,
            port,
            async _ => await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken),
            "/slow.xml",
            cancellationToken
        );

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(result.Message).Contains("time limit");
    }

    [Test]
    public async Task Resolve_MissingDocument_IsNotFound(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (listener, port) = StartListener();

        using var result = await ResolveAgainst(
            Loopback(),
            listener,
            port,
            c =>
            {
                c.Response.StatusCode = 404;
                return Task.CompletedTask;
            },
            "/missing.xml",
            cancellationToken
        );

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.NotFound);
    }
}
