namespace NetEvolve.Schemas.Schematron.Xslt.Modules;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>Evaluates the <c>use-when</c> condition of a top-level <c>xsl:include</c> or <c>xsl:import</c> before it is loaded.</summary>
/// <param name="element">The reference.</param>
/// <param name="systemId">The system identifier of the module that holds it, or <see langword="null"/>.</param>
/// <param name="problems">The sink that receives the problem of a condition that does not compile or fails.</param>
/// <param name="excluded"><see langword="true"/> when the condition is false.</param>
/// <returns><see langword="false"/> when a problem was reported.</returns>
internal delegate bool XsltReferenceCondition(
    XPathNode element,
    string? systemId,
    IProblemSink problems,
    out bool excluded
);
