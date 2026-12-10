namespace NetEvolve.Schemas.Schematron.Seams;

using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The channel of <c>xsl:result-document</c> (XSLT 3.0 section 19.1): a secondary result document goes there. The owner of the run
/// decides where it ends up; the stylesheet runner of <c>fn:transform</c> keeps it for the result map.
/// </summary>
internal interface IXsltResultDocuments
{
    /// <summary>Receives a secondary result document.</summary>
    /// <param name="href">The effective value of <c>href</c>, or an empty string when the attribute is absent.</param>
    /// <param name="document">The document node.</param>
    /// <param name="serialization">The serialization parameters of the instruction (<c>method</c>, <c>indent</c>, ...) as the map that fn:serialize reads, or <see langword="null"/> for none.</param>
    void Add(string href, XdmItem document, XdmMap? serialization = null);
}
