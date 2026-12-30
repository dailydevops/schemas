namespace NetEvolve.Schemas.XPath.Functions.Uris;

using System;

/// <summary>
/// The schemes that <c>fn:parse-uri</c> and <c>fn:build-uri</c> know (Functions and Operators 4.0): which ones are hierarchical, which are not,
/// and the default ports. The draft leaves the lists to the implementation (it names http, https, ftp, and ssh for the ports), so the lists here
/// are a decision of this library: a scheme that is in neither list is hierarchical when its remainder starts with a solidus.
/// </summary>
internal static class UriSchemes
{
    /// <summary>Determines whether a scheme is known to be hierarchical.</summary>
    /// <param name="scheme">The scheme; the comparison ignores the case.</param>
    /// <returns><see langword="true"/> for file, ftp, ftps, http, https, ldap, ldaps, sftp, ssh, telnet, ws, and wss.</returns>
    internal static bool IsHierarchical(string scheme) =>
        Matches(scheme, "http")
        || Matches(scheme, "https")
        || Matches(scheme, "ftp")
        || Matches(scheme, "ftps")
        || Matches(scheme, "sftp")
        || Matches(scheme, "ssh")
        || Matches(scheme, "file")
        || Matches(scheme, "ldap")
        || Matches(scheme, "ldaps")
        || Matches(scheme, "telnet")
        || Matches(scheme, "ws")
        || Matches(scheme, "wss");

    /// <summary>Determines whether a scheme is known not to be hierarchical.</summary>
    /// <param name="scheme">The scheme; the comparison ignores the case.</param>
    /// <returns><see langword="true"/> for about, cid, data, fax, geo, jar, javascript, magnet, mailto, mid, news, sip, sips, sms, tag, tel, and urn.</returns>
    internal static bool IsNonHierarchical(string scheme) =>
        Matches(scheme, "mailto")
        || Matches(scheme, "news")
        || Matches(scheme, "tel")
        || Matches(scheme, "urn")
        || Matches(scheme, "tag")
        || Matches(scheme, "jar")
        || Matches(scheme, "data")
        || Matches(scheme, "javascript")
        || Matches(scheme, "sms")
        || Matches(scheme, "fax")
        || Matches(scheme, "geo")
        || Matches(scheme, "magnet")
        || Matches(scheme, "sip")
        || Matches(scheme, "sips")
        || Matches(scheme, "about")
        || Matches(scheme, "cid")
        || Matches(scheme, "mid");

    /// <summary>Determines whether a port is the default port of a scheme.</summary>
    /// <param name="scheme">The scheme; the comparison ignores the case.</param>
    /// <param name="port">The port.</param>
    /// <returns><see langword="true"/> for 80 of http, 443 of https, 21 of ftp, and 22 of ssh.</returns>
    internal static bool IsDefaultPort(string scheme, long port) =>
        (port == 80 && Matches(scheme, "http"))
        || (port == 443 && Matches(scheme, "https"))
        || (port == 21 && Matches(scheme, "ftp"))
        || (port == 22 && Matches(scheme, "ssh"));

    private static bool Matches(string scheme, string known) =>
        string.Equals(scheme, known, StringComparison.OrdinalIgnoreCase);
}
