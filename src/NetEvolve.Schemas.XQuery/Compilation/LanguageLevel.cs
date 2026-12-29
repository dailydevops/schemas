namespace NetEvolve.Schemas.XQuery.Compilation;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Construction.Direct;

/// <summary>The language level of a compilation. The XPath version of the static context carries it through the parsers, the modules, and the compiler.</summary>
internal static class LanguageLevel
{
    /// <summary>Gets the language level of a version of the XPath grammar.</summary>
    /// <param name="version">The XPath version.</param>
    /// <returns>The level.</returns>
    public static XQueryVersion Of(XPathVersion version) =>
        version >= XPathVersion.V30 ? XQueryVersion.V30 : XQueryVersion.V10;

    /// <summary>Gets the version of the XPath grammar and function library of a level.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The XPath version.</returns>
    public static XPathVersion ToXPath(this XQueryVersion level) =>
        level == XQueryVersion.V30 ? XPathVersion.V30 : XPathVersion.V20;

    /// <summary>Gets a static context of a level.</summary>
    /// <param name="context">The static context of the caller.</param>
    /// <param name="level">The level.</param>
    /// <returns>The context itself when it has the XPath version of the level already, otherwise a copy that does.</returns>
    public static XPathStaticContext Apply(XPathStaticContext context, XQueryVersion level)
    {
        if (context.Version == level.ToXPath())
        {
            return context;
        }

        var result = context.ToBuilder().WithVersion(level.ToXPath()).Build();
        DirectConstructorSettings.Copy(context, result);
        return result;
    }
}
