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
        version >= XPathVersion.V40 ? XQueryVersion.V40
        : version >= XPathVersion.V31 ? XQueryVersion.V31
        : version >= XPathVersion.V30 ? XQueryVersion.V30
        : XQueryVersion.V10;

    /// <summary>Gets the version of the XPath grammar and function library of a level.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The XPath version.</returns>
    public static XPathVersion ToXPath(this XQueryVersion level) =>
        level switch
        {
            XQueryVersion.V40 => XPathVersion.V40,
            XQueryVersion.V31 => XPathVersion.V31,
            XQueryVersion.V30 => XPathVersion.V30,
            _ => XPathVersion.V20,
        };

    // The prefixes that the static context of XQuery 3.1 knows without a declaration (section "Static Context").
    private static readonly (string Prefix, string Namespace)[] Predeclared31 =
    [
        ("map", "http://www.w3.org/2005/xpath-functions/map"),
        ("array", "http://www.w3.org/2005/xpath-functions/array"),
        ("math", "http://www.w3.org/2005/xpath-functions/math"),
    ];

    // The prefixes that XQuery 4.0 adds to the list of predeclared prefixes (draft specification, "Static Context"): the namespace of the errors, of the
    // annotations and options of the language, and of the serialization parameters.
    private static readonly (string Prefix, string Namespace)[] Predeclared40 =
    [
        ("err", "http://www.w3.org/2005/xqt-errors"),
        ("xq", "http://www.w3.org/2012/xquery"),
        ("output", "http://www.w3.org/2010/xslt-xquery-serialization"),
    ];

    /// <summary>Gets a static context of a level.</summary>
    /// <param name="context">The static context of the caller.</param>
    /// <param name="level">The level.</param>
    /// <returns>The context itself when it has the XPath version of the level and its predeclared namespaces already, otherwise a copy that does. A prefix that the caller bound stays as it is.</returns>
    public static XPathStaticContext Apply(XPathStaticContext context, XQueryVersion level)
    {
        var missing = HasMissingPrefix(context, level);
        if (context.Version == level.ToXPath() && !missing)
        {
            return context;
        }

        var builder = context.ToBuilder().WithVersion(level.ToXPath());
        if (missing)
        {
            BindMissing(context, builder, Predeclared31, level >= XQueryVersion.V31);
            BindMissing(context, builder, Predeclared40, level >= XQueryVersion.V40);
        }

        var result = builder.Build();
        DirectConstructorSettings.Copy(context, result);
        return result;
    }

    private static void BindMissing(
        XPathStaticContext context,
        XPathStaticContext.Builder builder,
        (string Prefix, string Namespace)[] prefixes,
        bool applies
    )
    {
        if (!applies)
        {
            return;
        }

        foreach (var (prefix, namespaceName) in prefixes)
        {
            if (!context.TryResolveNamespace(prefix, out _))
            {
                _ = builder.WithNamespace(prefix, namespaceName);
            }
        }
    }

    private static bool HasMissingPrefix(XPathStaticContext context, XQueryVersion level) =>
        (level >= XQueryVersion.V31 && HasMissingPrefix(context, Predeclared31))
        || (level >= XQueryVersion.V40 && HasMissingPrefix(context, Predeclared40));

    private static bool HasMissingPrefix(XPathStaticContext context, (string Prefix, string Namespace)[] prefixes)
    {
        foreach (var (prefix, _) in prefixes)
        {
            if (!context.TryResolveNamespace(prefix, out _))
            {
                return true;
            }
        }

        return false;
    }
}
