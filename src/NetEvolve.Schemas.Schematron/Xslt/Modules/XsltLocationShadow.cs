namespace NetEvolve.Schemas.Schematron.Xslt.Modules;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>Evaluates the shadow attributes of an <c>xsl:package-location</c> while the modules are linked (#3078).</summary>
/// <param name="location">The <c>xsl:package-location</c> element.</param>
/// <param name="preceding">The declarations of the same package that come before it; the static ones are in scope.</param>
/// <param name="systemId">The system identifier of the module, or <see langword="null"/>.</param>
/// <param name="problems">The sink of the problems.</param>
/// <returns><see langword="false"/> when a problem was reported.</returns>
internal delegate bool XsltLocationShadow(
    XPathNode location,
    IReadOnlyList<XsltModuleDeclaration> preceding,
    string? systemId,
    IProblemSink problems
);
