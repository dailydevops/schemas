namespace NetEvolve.Schemas.XPath.Api;

internal static class XPathVersionExtensions
{
    /// <summary>The mask bit of a language version; XPath 4.0 sees the functions of XPath 3.1 and those that carry <see cref="XPathVersionMask.V40"/> (#50).</summary>
    internal static XPathVersionMask ToMask(this XPathVersion version) =>
        version == XPathVersion.V40
            ? XPathVersionMask.V31 | XPathVersionMask.V40
            : (XPathVersionMask)(1 << (int)version);
}
