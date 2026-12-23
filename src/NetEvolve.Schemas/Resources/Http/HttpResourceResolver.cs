#pragma warning disable CA1859, CA2000 // The handler is owned by the HttpClient that wraps it; the factory returns the base type shared by both framework branches.

namespace NetEvolve.Schemas.Resources.Http;

using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources.Default;

/// <summary>Fetches resources over HTTP or HTTPS with an allow list, redirect handling, and size and time limits. Deny by default.</summary>
/// <remarks>
/// <para>
/// A request is served only when its scheme and host are on the allow lists of <see cref="HttpResourceResolverOptions"/>, it carries
/// no user information, and (unless private addresses are allowed) its host is or resolves to public addresses only. Redirects are
/// followed by the resolver itself, up to <see cref="HttpResourceResolverOptions.MaxRedirects"/>, and every target passes the same
/// checks again. Proxies, cookies, and automatic decompression are off. A refusal, a miss, a limit, and a transport failure are
/// results, never exceptions; only cancellation by the caller throws <see cref="OperationCanceledException"/>.
/// </para>
/// <para>
/// Limitations: the resolver blocks the calling thread (the contract is synchronous) while a pooled thread does the I/O; on
/// netstandard2.0 the address check resolves the host name before the request, so a DNS answer that changes in between is not caught
/// (net5.0 and later validate the address of the actual connection); the time limit covers one whole resolution; only
/// <c>GET</c> is used; there is no cache.
/// </para>
/// <para>The resolver owns its <see cref="HttpClient"/>; dispose it when it is no longer used.</para>
/// </remarks>
public sealed class HttpResourceResolver : IResourceResolver, IDisposable
{
    private const int BufferSize = 8192;

    private readonly HttpResourceResolverOptions _options;
    private readonly HttpClient _client;
    private readonly Func<string, IPAddress[]> _resolveHost;

    /// <summary>Initializes a new instance of the <see cref="HttpResourceResolver"/> class.</summary>
    /// <param name="options">The options; <see cref="HttpResourceResolverOptions.Default"/> denies every request.</param>
    public HttpResourceResolver(HttpResourceResolverOptions options)
        : this(options, CreateHandler(options), Dns.GetHostAddresses) { }

    internal HttpResourceResolver(
        HttpResourceResolverOptions options,
        HttpMessageHandler handler,
        Func<string, IPAddress[]> resolveHost
    )
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(resolveHost);

        _options = options;
        _resolveHost = resolveHost;
        _client = new HttpClient(handler, disposeHandler: true) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
    }

    /// <inheritdoc />
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    /// <exception cref="ObjectDisposedException">The resolver is disposed.</exception>
    public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var text = request.ResolvedUri ?? UriReference.Resolve(request.Reference, request.BaseUri).Uri;
        if (text is null || !Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            return Deny(in request, text ?? request.Reference, "the reference is invalid or has no absolute base");
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(_options.Timeout);
        var kind = request.Kind;
        var accept = request.Accept;
        var acceptLanguage = request.AcceptLanguage;
        var token = limit.Token;
        var baseUri = request.BaseUri;
        try
        {
#pragma warning disable VSTHRD002 // The resolver contract is synchronous; a pooled thread runs the I/O so no synchronization context can deadlock.
            return Task.Run(() => FetchAsync(kind, uri, baseUri, accept, acceptLanguage, token), CancellationToken.None)
                .GetAwaiter()
                .GetResult();
#pragma warning restore VSTHRD002
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Deny(kind, text, baseUri, "the time limit of the resolver was exceeded");
        }
        catch (Exception e) when (e is HttpRequestException or IOException or SocketException)
        {
            return Deny(kind, text, baseUri, "the request failed");
        }
    }

    /// <summary>Releases the HTTP client of the resolver.</summary>
    public void Dispose() => _client.Dispose();

    private static HttpMessageHandler CreateHandler(HttpResourceResolverOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

#if NET5_0_OR_GREATER
        var allowPrivate = options.AllowPrivateAddresses;
        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = options.Timeout,
            ConnectCallback = (context, token) => ConnectAsync(context, allowPrivate, token),
        };
#else
        return new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.None,
        };
#endif
    }

#if NET5_0_OR_GREATER
    // Validates the address that is actually connected to, which closes the gap between the name check and the connection.
    private static async ValueTask<Stream> ConnectAsync(
        SocketsHttpConnectionContext context,
        bool allowPrivate,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var host = context.DnsEndPoint.Host;
        var addresses = IPAddress.TryParse(host, out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
        if (addresses.Length == 0)
        {
            throw new HttpRequestException("The host has no address.");
        }

        foreach (var address in addresses)
        {
            if (!allowPrivate && HttpAddressPolicy.IsRestricted(address))
            {
                throw new HttpRequestException("The host resolves to a non-public address.");
            }
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket
                .ConnectAsync(new IPEndPoint(addresses[0], context.DnsEndPoint.Port), cancellationToken)
                .ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
#endif

    private async Task<ResourceResult> FetchAsync(
        ResourceKind kind,
        Uri first,
        string? baseUri,
        string? accept,
        string? acceptLanguage,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var current = Strip(first);
        for (var hop = 0; ; hop++)
        {
            var refusal = Check(current);
            if (refusal is not null)
            {
                return Deny(kind, current.AbsoluteUri, baseUri, refusal);
            }

            using var message = new HttpRequestMessage(HttpMethod.Get, current);
            _ = accept is not null && message.Headers.Accept.TryParseAdd(accept);
            _ = acceptLanguage is not null && message.Headers.AcceptLanguage.TryParseAdd(acceptLanguage);

            using var response = await _client
                .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            var status = (int)response.StatusCode;
            if (status is 301 or 302 or 303 or 307 or 308)
            {
                if (hop >= _options.MaxRedirects)
                {
                    return Deny(kind, current.AbsoluteUri, baseUri, "the redirect limit was exceeded");
                }

                var location = response.Headers.Location;
                // TryCreate: a reference such as "//[bad" parses as relative and then gives no URI against the base.
                if (location is null || !Uri.TryCreate(current, location, out var next))
                {
                    return Deny(kind, current.AbsoluteUri, baseUri, "a redirect has no valid Location");
                }

                current = Strip(next);
                continue;
            }

            if (status == 200)
            {
                return await ReadAsync(kind, current, baseUri, response, cancellationToken).ConfigureAwait(false);
            }

            return status is 404 or 410
                ? ResourceResult.NotFound(
                    $"{CoreDiagnosticCodes.ResourceNotFound}: {kind} resource '{current.AbsoluteUri}' does not exist (HTTP {status.ToString(CultureInfo.InvariantCulture)})."
                )
                : Deny(
                    kind,
                    current.AbsoluteUri,
                    baseUri,
                    $"the server answered HTTP {status.ToString(CultureInfo.InvariantCulture)}"
                );
        }
    }

    private async Task<ResourceResult> ReadAsync(
        ResourceKind kind,
        Uri uri,
        string? baseUri,
        HttpResponseMessage response,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var max = _options.MaxResponseBytes;
        if (response.Content.Headers.ContentLength > max)
        {
            return TooLarge(kind, uri, baseUri, max);
        }

        using var body = new MemoryStream();
        var buffer = new byte[BufferSize];
#if NET5_0_OR_GREATER
        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
#else
        using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
#endif
        int read;
#if NET5_0_OR_GREATER
        while ((read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) > 0)
#else
        while ((read = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
#endif
        {
            if (body.Length + read > max)
            {
                return TooLarge(kind, uri, baseUri, max);
            }

#if NET5_0_OR_GREATER
            await body.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
#else
            await body.WriteAsync(buffer, 0, read, cancellationToken).ConfigureAwait(false);
#endif
        }

        return ResourceResult.Found(body.ToArray(), uri.AbsoluteUri);
    }

    /// <summary>Returns the refusal reason of a URI, or <see langword="null"/> when it may be requested.</summary>
    private string? Check(Uri uri)
    {
        if (Array.IndexOf(_options.SchemesArray, uri.Scheme) < 0)
        {
            return "the scheme is not on the allow list";
        }

        if (uri.UserInfo.Length > 0)
        {
            return "a URI with user information is refused";
        }

        var host = HttpResourceResolverOptions.HostKey(uri.IdnHost);
        if (Array.IndexOf(_options.HostsArray, host) < 0)
        {
            return "the host is not on the allow list";
        }

        if (_options.AllowPrivateAddresses)
        {
            return null;
        }

        IPAddress[] addresses;
        if (IPAddress.TryParse(host, out var literal))
        {
            addresses = [literal];
        }
        else
        {
            try
            {
                addresses = _resolveHost(host);
            }
            catch (Exception e) when (e is SocketException or ArgumentException)
            {
                return "the host name could not be resolved";
            }
        }

        if (addresses.Length == 0)
        {
            return "the host name has no address";
        }

        foreach (var address in addresses)
        {
            if (HttpAddressPolicy.IsRestricted(address))
            {
                return "the host is or resolves to a non-public address";
            }
        }

        return null;
    }

    private static Uri Strip(Uri uri) =>
        uri.Fragment.Length == 0
            ? uri
            : new Uri(uri.GetComponents(UriComponents.AbsoluteUri & ~UriComponents.Fragment, UriFormat.UriEscaped));

    private static ResourceResult TooLarge(ResourceKind kind, Uri uri, string? baseUri, long max) =>
        ResourceResult.Denied(
            $"{CoreDiagnosticCodes.ResourceSizeLimitExceeded}: {kind} resource '{uri.AbsoluteUri}' exceeds the response limit of {max.ToString(CultureInfo.InvariantCulture)} bytes (base URI '{baseUri ?? "(none)"}')."
        );

    private static ResourceResult Deny(in ResourceRequest request, string uri, string reason) =>
        Deny(request.Kind, uri, request.BaseUri, reason);

    private static ResourceResult Deny(ResourceKind kind, string uri, string? baseUri, string reason) =>
        ResourceResult.Denied(
            $"{CoreDiagnosticCodes.ResourceDenied}: {kind} resource '{uri}' was denied: {reason} (base URI '{baseUri ?? "(none)"}')."
        );
}
