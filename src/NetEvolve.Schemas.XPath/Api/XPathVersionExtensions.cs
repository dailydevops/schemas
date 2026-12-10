namespace NetEvolve.Schemas.XPath.Api;

internal static class XPathVersionExtensions
{
    /// <summary>The mask bit of a language version; XPath 4.0 shares the functions of XPath 3.1 until its own library is registered (#50).</summary>
    internal static XPathVersionMask ToMask(this XPathVersion version) =>
        version == XPathVersion.V40 ? XPathVersionMask.V31 : (XPathVersionMask)(1 << (int)version);
}
