namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Dates;

using NetEvolve.Schemas.XPath.Api;

/// <summary>The EXSLT Dates and Times module (<c>http://exslt.org/dates-and-times</c>), a library of the <c>exslt</c> binding (#68).</summary>
internal static class ExsltDates
{
    /// <summary>The namespace of the module.</summary>
    internal const string Namespace = "http://exslt.org/dates-and-times";

    /// <summary>Gets the expanded name of a function of the module.</summary>
    /// <param name="localName">The local name.</param>
    /// <returns>The name.</returns>
    internal static XPathQName Name(string localName) => new(Namespace, localName);

    /// <summary>Creates the library of the module.</summary>
    /// <returns>The library.</returns>
    internal static XPathFunctionLibrary Create() => new("exslt-dates", ExsltDateFunction.Create());
}
