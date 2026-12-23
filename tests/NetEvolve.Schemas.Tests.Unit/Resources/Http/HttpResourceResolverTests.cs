#pragma warning disable CA2000 // The resolver owns and disposes the handler that a test passes in.

namespace NetEvolve.Schemas.Tests.Unit.Resources.Http;

using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Http;

internal sealed class HttpResourceResolverTests
{
    private static readonly IPAddress[] Public = [IPAddress.Parse("93.184.216.34")];

    private static readonly HttpResourceResolverOptions Allowing = HttpResourceResolverOptions
        .Default.WithAllowedSchemes("https")
        .WithAllowedHosts("schemas.example.org", "cdn.example.org");

    private static HttpResponseMessage Ok(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };

    private static HttpResponseMessage Redirect(HttpStatusCode code, string? location)
    {
        var response = new HttpResponseMessage(code);
        if (location is not null)
        {
            response.Headers.TryAddWithoutValidation("Location", location);
        }

        return response;
    }

    private static HttpResourceResolver Create(
        HttpResourceResolverOptions options,
        FakeHttpHandler handler,
        IPAddress[]? addresses = null
    ) => new(options, handler, _ => addresses ?? Public);

    private static ResourceRequest Request(string reference, string? baseUri = null, string? accept = null) =>
        new(ResourceKind.SchemaDocument, reference, baseUri, null, accept: accept);

    [Test]
    public async Task Resolve_DefaultOptions_DeniesEverythingWithoutAnyRequest(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("x")));
        using var resolver = Create(HttpResourceResolverOptions.Default, handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(result.Message).Contains("NES0100");
        await Assert.That(handler.Requests).IsEmpty();
    }

    [Test]
    public async Task Resolve_AllowedHost_ReturnsContentAndFinalUri(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("<xs:schema/>")));
        using var resolver = Create(Allowing, handler);
        var request = Request("https://Schemas.Example.org/a.xsd#frag", accept: "application/xml");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
        await Assert.That(System.Text.Encoding.UTF8.GetString(result.Content.ToArray())).IsEqualTo("<xs:schema/>");
        await Assert.That(result.SystemId).IsEqualTo("https://schemas.example.org/a.xsd");
        await Assert.That(handler.Requests[0].Fragment).IsEmpty();
        await Assert.That(handler.Accepts[0]).IsEqualTo("application/xml");
    }

    [Test]
    public async Task Resolve_RelativeReferenceWithBase_IsResolvedAgainstTheBase(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("x")));
        using var resolver = Create(Allowing, handler);
        var request = Request("../b.xsd", "https://schemas.example.org/dir/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
        await Assert.That(handler.Requests[0].AbsoluteUri).IsEqualTo("https://schemas.example.org/b.xsd");
    }

    [Test]
    [Arguments("b.xsd", null)]
    [Arguments("http://[bad", null)]
    [Arguments("https://user:pw@schemas.example.org/a.xsd", null)]
    [Arguments("https://schemas.example.org:70000/a.xsd", null)]
    [Arguments("ftp://schemas.example.org/a.xsd", null)]
    [Arguments("http://schemas.example.org/a.xsd", null)]
    [Arguments("https://other.example.org/a.xsd", null)]
    [Arguments("https://schemas.example.org.evil.test/a.xsd", null)]
    [Arguments("file:///etc/passwd", null)]
    public async Task Resolve_RefusedReference_DeniesWithoutRequest(
        string reference,
        string? baseUri,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("x")));
        using var resolver = Create(Allowing, handler);
        var request = Request(reference, baseUri);

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(handler.Requests).IsEmpty();
    }

    [Test]
    public async Task Resolve_PrivateLiteralAddress_IsDeniedUnlessAllowed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("x")));
        var listed = Allowing.WithAllowedHosts("10.0.0.5", "[::1]");
        var request = Request("https://10.0.0.5/a.xsd");
        var request6 = Request("https://[::1]/a.xsd");

        using var strict = Create(listed, handler);
        using var denied = strict.Resolve(in request, cancellationToken);
        using var denied6 = strict.Resolve(in request6, cancellationToken);
        using var relaxed = Create(listed.WithAllowPrivateAddresses(true), handler);
        using var allowed = relaxed.Resolve(in request, cancellationToken);

        await Assert.That(denied.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(denied6.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(allowed.Status).IsEqualTo(ResourceStatus.Found);
        await Assert.That(handler.Requests.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("10.1.2.3")]
    [Arguments("169.254.169.254")]
    [Arguments("127.0.0.1")]
    public async Task Resolve_HostResolvingToNonPublicAddress_IsDenied(
        string address,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("x")));
        using var resolver = Create(Allowing, handler, [Public[0], IPAddress.Parse(address)]);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(handler.Requests).IsEmpty();
    }

    [Test]
    public async Task Resolve_HostWithoutAddresses_IsDenied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("x")));
        using var resolver = Create(Allowing, handler, []);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
    }

    [Test]
    public async Task Resolve_DnsFailure_IsDenied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("x")));
        using var resolver = new HttpResourceResolver(Allowing, handler, _ =>
            throw new System.Net.Sockets.SocketException()
        );
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(handler.Requests).IsEmpty();
    }

    [Test]
    [Arguments(HttpStatusCode.MovedPermanently)]
    [Arguments(HttpStatusCode.Found)]
    [Arguments(HttpStatusCode.SeeOther)]
    [Arguments(HttpStatusCode.TemporaryRedirect)]
    [Arguments(HttpStatusCode.PermanentRedirect)]
    public async Task Resolve_RedirectToAllowedHost_IsFollowed(HttpStatusCode code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler(
            (request, _) =>
                Task.FromResult(
                    request.RequestUri!.Host == "schemas.example.org"
                        ? Redirect(code, "https://cdn.example.org/final.xsd")
                        : Ok("done")
                )
        );
        using var resolver = Create(Allowing, handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
        await Assert.That(result.SystemId).IsEqualTo("https://cdn.example.org/final.xsd");
        await Assert.That(handler.Requests.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Resolve_RelativeRedirect_IsResolvedAgainstTheCurrentUri(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler(
            (request, _) =>
                Task.FromResult(
                    request.RequestUri!.AbsolutePath == "/a/old.xsd"
                        ? Redirect(HttpStatusCode.Found, "new.xsd")
                        : Ok("done")
                )
        );
        using var resolver = Create(Allowing, handler);
        var request = Request("https://schemas.example.org/a/old.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.SystemId).IsEqualTo("https://schemas.example.org/a/new.xsd");
    }

    [Test]
    [Arguments("//")]
    [Arguments("//[bad")]
    [Arguments("//a:99999/x")]
    public async Task Resolve_RedirectThatGivesNoUri_IsDeniedWithoutException(
        string location,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Redirect(HttpStatusCode.Found, location)));
        using var resolver = Create(Allowing, handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(result.Message).Contains("Location");
        await Assert.That(handler.Requests.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("https://evil.example.net/a.xsd")]
    [Arguments("http://schemas.example.org/a.xsd")]
    [Arguments("https://10.0.0.1/a.xsd")]
    [Arguments("https://user:pw@cdn.example.org/a.xsd")]
    [Arguments("file:///etc/passwd")]
    [Arguments("http://[bad")]
    public async Task Resolve_RedirectToDisallowedTarget_IsDeniedAndNotFollowed(
        string target,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Redirect(HttpStatusCode.Found, target)));
        using var resolver = Create(Allowing.WithAllowedHosts("evil.example.net", "10.0.0.1"), handler);
        var strict = Allowing;
        using var strictResolver = Create(strict, handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = strictResolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(handler.Requests.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Resolve_RedirectWithoutLocation_IsDenied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Redirect(HttpStatusCode.Found, null)));
        using var resolver = Create(Allowing, handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
    }

    [Test]
    public async Task Resolve_MoreRedirectsThanTheLimit_IsDenied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler(
            (_, _) => Task.FromResult(Redirect(HttpStatusCode.Found, "https://schemas.example.org/loop.xsd"))
        );
        using var resolver = Create(Allowing.WithMaxRedirects(2), handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(result.Message).Contains("redirect");
        await Assert.That(handler.Requests.Count).IsEqualTo(3);
    }

    [Test]
    public async Task Resolve_ZeroRedirectsAllowed_DeniesTheFirstRedirect(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler(
            (_, _) => Task.FromResult(Redirect(HttpStatusCode.Found, "https://cdn.example.org/a.xsd"))
        );
        using var resolver = Create(Allowing.WithMaxRedirects(0), handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(handler.Requests.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments(HttpStatusCode.NotFound, ResourceStatus.NotFound)]
    [Arguments(HttpStatusCode.Gone, ResourceStatus.NotFound)]
    [Arguments(HttpStatusCode.Unauthorized, ResourceStatus.Denied)]
    [Arguments(HttpStatusCode.Forbidden, ResourceStatus.Denied)]
    [Arguments(HttpStatusCode.InternalServerError, ResourceStatus.Denied)]
    [Arguments(HttpStatusCode.NoContent, ResourceStatus.Denied)]
    public async Task Resolve_StatusCode_MapsToTheResultStatus(
        HttpStatusCode code,
        ResourceStatus expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(new HttpResponseMessage(code)));
        using var resolver = Create(Allowing, handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(expected);
    }

    [Test]
    public async Task Resolve_DeclaredLengthOverTheLimit_FailsWithTheSizeDiagnostic(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok(new string('a', 100))));
        using var resolver = Create(Allowing.WithMaxResponseBytes(50), handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(result.Message).Contains("NES0007");
    }

    [Test]
    public async Task Resolve_UndeclaredLengthOverTheLimit_FailsWithTheSizeDiagnostic(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler(
            (_, _) =>
                Task.FromResult(
                    new HttpResponseMessage(HttpStatusCode.OK) { Content = new UnknownLengthContent(new byte[100]) }
                )
        );
        using var resolver = Create(Allowing.WithMaxResponseBytes(50), handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(result.Message).Contains("NES0007");
    }

    [Test]
    public async Task Resolve_UndeclaredLengthWithinTheLimit_ReturnsAllBytes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler(
            (_, _) =>
                Task.FromResult(
                    new HttpResponseMessage(HttpStatusCode.OK) { Content = new UnknownLengthContent(new byte[50]) }
                )
        );
        using var resolver = Create(Allowing.WithMaxResponseBytes(50), handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
        await Assert.That(result.Content.Length).IsEqualTo(50);
    }

    [Test]
    public async Task Resolve_SlowResponse_FailsWithTheTimeLimit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler(
            async (_, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return Ok("never");
            }
        );
        using var resolver = Create(Allowing.WithTimeout(TimeSpan.FromMilliseconds(100)), handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(result.Message).Contains("time limit");
    }

    [Test]
    public async Task Resolve_CallerCancellation_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler(
            async (_, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return Ok("never");
            }
        );
        using var resolver = Create(Allowing, handler);
        using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var token = source.Token;

        await Assert
            .That(() =>
            {
                var request = Request("https://schemas.example.org/a.xsd");
                return resolver.Resolve(in request, token);
            })
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Resolve_AlreadyCanceled_ThrowsWithoutRequest(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("x")));
        using var resolver = Create(Allowing, handler);
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var token = source.Token;

        await Assert
            .That(() =>
            {
                var request = Request("https://schemas.example.org/a.xsd");
                return resolver.Resolve(in request, token);
            })
            .Throws<OperationCanceledException>();
        await Assert.That(handler.Requests).IsEmpty();
    }

    [Test]
    public async Task Resolve_TransportFailure_IsDeniedNotThrown(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => throw new HttpRequestException("connection refused"));
        using var resolver = Create(Allowing, handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(result.Message).Contains("NES0100");
    }

    [Test]
    public async Task Resolve_BodyReadFailure_IsDeniedNotThrown(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new FailingContent() })
        );
        using var resolver = Create(Allowing, handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
    }

    [Test]
    public async Task Resolve_AfterDispose_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("x")));
        var resolver = Create(Allowing, handler);
        resolver.Dispose();
        resolver.Dispose();

        await Assert
            .That(() =>
            {
                var request = Request("https://schemas.example.org/a.xsd");
                return resolver.Resolve(in request, cancellationToken);
            })
            .Throws<ObjectDisposedException>();
    }

    [Test]
    public async Task Resolve_ResolvedUriOfTheRequest_IsUsedAsIs(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("x")));
        using var resolver = Create(Allowing, handler);
        var request = new ResourceRequest(
            ResourceKind.SchemaDocument,
            "ignored.xsd",
            null,
            "https://schemas.example.org/resolved.xsd"
        );

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
        await Assert.That(handler.Requests[0].AbsoluteUri).IsEqualTo("https://schemas.example.org/resolved.xsd");
    }

    [Test]
    public async Task Resolve_EmptyRequest_IsDenied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("x")));
        using var resolver = Create(Allowing, handler);
        var request = default(ResourceRequest);

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(handler.Requests).IsEmpty();
    }

    [Test]
    public async Task Resolve_HostNameRejectedByTheResolver_IsDenied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("x")));
        using var resolver = new HttpResourceResolver(Allowing, handler, _ => throw new ArgumentException("bad"));
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(handler.Requests).IsEmpty();
    }

    [Test]
    public async Task Resolve_ContentNegotiationHints_AreForwardedWhenTheyParse(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string? language = null;
        string? accept = null;
        var handler = new FakeHttpHandler(
            (message, _) =>
            {
                language = message.Headers.AcceptLanguage.ToString();
                accept = message.Headers.Accept.ToString();
                return Task.FromResult(Ok("x"));
            }
        );
        using var resolver = Create(Allowing, handler);
        var request = new ResourceRequest(
            ResourceKind.SchemaDocument,
            "https://schemas.example.org/a.xsd",
            null,
            null,
            accept: "not a media type;;;",
            acceptLanguage: "de"
        );

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
        await Assert.That(language).IsEqualTo("de");
        await Assert.That(accept).IsEmpty();
    }

    [Test]
    public async Task Resolve_UnparsableAcceptLanguage_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(Ok("x")));
        using var resolver = Create(Allowing, handler);
        var request = new ResourceRequest(
            ResourceKind.SchemaDocument,
            "https://schemas.example.org/a.xsd",
            null,
            null,
            acceptLanguage: "@@@"
        );

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
    }

    [Test]
    public async Task Resolve_RedirectTargetWithFragment_IsRequestedWithoutIt(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler(
            (message, _) =>
                Task.FromResult(
                    message.RequestUri!.Host == "schemas.example.org"
                        ? Redirect(HttpStatusCode.Found, "https://cdn.example.org/final.xsd#part")
                        : Ok("done")
                )
        );
        using var resolver = Create(Allowing, handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
        await Assert.That(handler.Requests[1].Fragment).IsEmpty();
    }

    [Test]
    public async Task Resolve_RedirectToUserInfoTarget_IsDenied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var handler = new FakeHttpHandler(
            (_, _) => Task.FromResult(Redirect(HttpStatusCode.Found, "https://u:p@cdn.example.org/final.xsd"))
        );
        using var resolver = Create(Allowing, handler);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(handler.Requests.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Constructor_NullArguments_Throw(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(() => new HttpResourceResolver(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => new HttpResourceResolver(Allowing, null!, _ => Public)).Throws<ArgumentNullException>();
        await Assert
            .That(() =>
                new HttpResourceResolver(
                    Allowing,
                    new FakeHttpHandler((_, _) => throw new InvalidOperationException()),
                    null!
                )
            )
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task PublicConstructor_ProducesAWorkingDenyByDefaultResolver(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var resolver = new HttpResourceResolver(HttpResourceResolverOptions.Default);
        var request = Request("https://schemas.example.org/a.xsd");

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Denied);
    }

    private sealed class UnknownLengthContent(byte[] bytes) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            stream.WriteAsync(bytes, 0, bytes.Length);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private sealed class FailingContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            throw new IOException("reset");

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
