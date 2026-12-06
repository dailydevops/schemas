#pragma warning disable CA1308 // Host names and schemes are compared in lower case, the form that URIs normalize to.

namespace NetEvolve.Schemas.Resources.Http;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Net;

/// <summary>
/// The immutable configuration of an <see cref="HttpResourceResolver"/>. <see cref="Default"/> allows nothing: the scheme and host
/// allow lists are empty, private networks are refused, and the limits are conservative.
/// </summary>
/// <remarks>Every <c>With</c> method returns a new instance and leaves this one unchanged.</remarks>
public sealed class HttpResourceResolverOptions
{
    /// <summary>The highest value that <see cref="WithMaxRedirects"/> accepts.</summary>
    public const int MaxRedirectsCeiling = 20;

    private static readonly TimeSpan TimeoutCeiling = TimeSpan.FromMinutes(10);

    private HttpResourceResolverOptions(
        string[] schemes,
        string[] hosts,
        bool allowPrivateAddresses,
        int maxRedirects,
        long maxResponseBytes,
        TimeSpan timeout
    )
    {
        SchemesArray = schemes;
        HostsArray = hosts;
        AllowedSchemes = new ReadOnlyCollection<string>(schemes);
        AllowedHosts = new ReadOnlyCollection<string>(hosts);
        AllowPrivateAddresses = allowPrivateAddresses;
        MaxRedirects = maxRedirects;
        MaxResponseBytes = maxResponseBytes;
        Timeout = timeout;
    }

    /// <summary>Gets the deny-by-default options: no scheme, no host, no private address, five redirects, 4 MiB, 30 seconds.</summary>
    public static HttpResourceResolverOptions Default { get; } =
        new([], [], allowPrivateAddresses: false, 5, 4L * 1024 * 1024, TimeSpan.FromSeconds(30));

    /// <summary>Gets the schemes that may be requested, lower case; <c>http</c> and <c>https</c> are the only possible entries. Empty by default.</summary>
    public IReadOnlyList<string> AllowedSchemes { get; }

    /// <summary>Gets the hosts that may be requested, lower case without a trailing dot and without brackets; matched exactly, so a subdomain needs its own entry. Empty by default.</summary>
    public IReadOnlyList<string> AllowedHosts { get; }

    /// <summary>Gets a value indicating whether loopback, link-local, private, and other non-public addresses may be requested. <see langword="false"/> by default.</summary>
    public bool AllowPrivateAddresses { get; }

    /// <summary>Gets the number of redirects that are followed; zero refuses the first redirect.</summary>
    public int MaxRedirects { get; }

    /// <summary>Gets the maximum size of a response body in bytes.</summary>
    public long MaxResponseBytes { get; }

    /// <summary>Gets the time limit for one resolution, redirects and body included.</summary>
    public TimeSpan Timeout { get; }

    /// <summary>Returns options with the given schemes allowed instead of the current ones.</summary>
    /// <param name="schemes">Any of <c>http</c> and <c>https</c>, case-insensitive.</param>
    /// <returns>The new options.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="schemes"/> is <see langword="null"/>, or an entry is <see langword="null"/> or blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An entry is neither <c>http</c> nor <c>https</c>.</exception>
    public HttpResourceResolverOptions WithAllowedSchemes(params string[] schemes)
    {
        ArgumentNullException.ThrowIfNull(schemes);

        var normalized = new string[schemes.Length];
        for (var i = 0; i < schemes.Length; i++)
        {
            ArgumentNullException.ThrowIfNullOrWhiteSpace(schemes[i]);

            normalized[i] = schemes[i].ToLowerInvariant();
            ArgumentOutOfRangeException.ThrowIfEqual(normalized[i] is "http" or "https", false);
        }

        return new(normalized, HostsArray, AllowPrivateAddresses, MaxRedirects, MaxResponseBytes, Timeout);
    }

    /// <summary>Returns options with the given hosts allowed instead of the current ones.</summary>
    /// <param name="hosts">Host names or IP literals (an IPv6 literal in brackets or without), compared case-insensitively and exactly. A wildcard, a scheme, a port, or a path is not a host.</param>
    /// <returns>The new options.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="hosts"/> is <see langword="null"/>, or an entry is <see langword="null"/> or blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An entry is not a valid host name or IP literal.</exception>
    public HttpResourceResolverOptions WithAllowedHosts(params string[] hosts)
    {
        ArgumentNullException.ThrowIfNull(hosts);

        var normalized = new string[hosts.Length];
        for (var i = 0; i < hosts.Length; i++)
        {
            ArgumentNullException.ThrowIfNullOrWhiteSpace(hosts[i]);
            ArgumentOutOfRangeException.ThrowIfEqual((int)Uri.CheckHostName(hosts[i]), (int)UriHostNameType.Unknown);

            normalized[i] = HostKey(hosts[i]);
        }

        return new(SchemesArray, normalized, AllowPrivateAddresses, MaxRedirects, MaxResponseBytes, Timeout);
    }

    /// <summary>Returns options that do or do not allow non-public addresses.</summary>
    /// <param name="allow"><see langword="true"/> to allow loopback, link-local, private, and other non-public addresses; this removes the protection against server-side request forgery for the allowed hosts.</param>
    /// <returns>The new options.</returns>
    public HttpResourceResolverOptions WithAllowPrivateAddresses(bool allow) =>
        new(SchemesArray, HostsArray, allow, MaxRedirects, MaxResponseBytes, Timeout);

    /// <summary>Returns options with another redirect limit.</summary>
    /// <param name="maxRedirects">The number of redirects to follow, from zero to <see cref="MaxRedirectsCeiling"/>.</param>
    /// <returns>The new options.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxRedirects"/> is out of range.</exception>
    public HttpResourceResolverOptions WithMaxRedirects(int maxRedirects)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxRedirects, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxRedirects, MaxRedirectsCeiling);

        return new(SchemesArray, HostsArray, AllowPrivateAddresses, maxRedirects, MaxResponseBytes, Timeout);
    }

    /// <summary>Returns options with another response size limit.</summary>
    /// <param name="maxResponseBytes">The limit in bytes, from one to <see cref="ValidationLimits.MaxResourceSizeCeiling"/>.</param>
    /// <returns>The new options.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxResponseBytes"/> is out of range.</exception>
    public HttpResourceResolverOptions WithMaxResponseBytes(long maxResponseBytes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxResponseBytes, 1L);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxResponseBytes, ValidationLimits.MaxResourceSizeCeiling);

        return new(SchemesArray, HostsArray, AllowPrivateAddresses, MaxRedirects, maxResponseBytes, Timeout);
    }

    /// <summary>Returns options with another time limit.</summary>
    /// <param name="timeout">The limit for one resolution, greater than zero and at most ten minutes.</param>
    /// <returns>The new options.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is out of range.</exception>
    public HttpResourceResolverOptions WithTimeout(TimeSpan timeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.FromTicks(1));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(timeout, TimeoutCeiling);

        return new(SchemesArray, HostsArray, AllowPrivateAddresses, MaxRedirects, MaxResponseBytes, timeout);
    }

    /// <summary>Gets the comparison key of a host: lower case, without brackets and without a trailing dot.</summary>
    internal static string HostKey(string host) => host.Trim('[', ']').TrimEnd('.').ToLowerInvariant();

    /// <summary>Gets the schemes as the array that backs <see cref="AllowedSchemes"/>; never exposed, so it cannot be mutated.</summary>
    internal string[] SchemesArray { get; }

    /// <summary>Gets the hosts as the array that backs <see cref="AllowedHosts"/>; never exposed, so it cannot be mutated.</summary>
    internal string[] HostsArray { get; }
}
