namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Regexp;

using NetEvolve.Schemas.XPath.Api;

/// <summary>The EXSLT Regular Expressions module (<c>http://exslt.org/regular-expressions</c>), a library of the <c>exslt</c> binding (#68).</summary>
internal static class ExsltRegexp
{
    /// <summary>The namespace of the module.</summary>
    internal const string Namespace = "http://exslt.org/regular-expressions";

    /// <summary>Gets the expanded name of a function of the module.</summary>
    /// <param name="localName">The local name.</param>
    /// <returns>The name.</returns>
    internal static XPathQName Name(string localName) => new(Namespace, localName);

    /// <summary>Creates the library of the module.</summary>
    /// <returns>The library.</returns>
    internal static XPathFunctionLibrary Create() =>
        new("exslt-regexp", [.. ExsltRegexpFunction.Create(), .. ExsltRegexpMatchFunction.Create()]);
}
