namespace NetEvolve.Schemas.Schematron.Seams;

using NetEvolve.Schemas.Xml.Contracts;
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
    /// <param name="raw">The raw result: the constructed document node, or the value of <see langword="select"/> (XSLT 4.0).</param>
    /// <param name="serialization">The serialization parameters of the instruction (<c>method</c>, <c>indent</c>, ...) as the map that fn:serialize reads, or <see langword="null"/> for none.</param>
    /// <param name="format">The expanded name <c>Q{uri}local</c> of the output definition that the <c>format</c> attribute selects, the text of an invalid effective value, or <see langword="null"/> for the unnamed definition.</param>
    /// <param name="characterMaps">The expanded names of the character maps of the <c>use-character-maps</c> attribute, or <see langword="null"/> for none.</param>
    /// <param name="owner">The owner of the declaration that holds the instruction: the output definitions of that owner apply (#2767); the empty string for the principal module.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <param name="problem">Why the document is refused when the result is <see langword="false"/>.</param>
    bool TryAdd(
        string href,
        XdmSequence raw,
        XdmMap? serialization,
        string? format,
        string[]? characterMaps,
        string owner,
        DocumentLocation location,
        out SchematronProblem problem
    );
}
