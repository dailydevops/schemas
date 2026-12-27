namespace NetEvolve.Schemas.Schematron.Xslt.Modules;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Evaluates the shadow attributes of the root element of a stylesheet module before the module is linked, so that a shadow
/// <c>_fixed-namespaces</c> is known when the bindings of the module are read. No static parameter or variable is in scope there.
/// </summary>
/// <param name="root">The root element of the module.</param>
/// <param name="systemId">The system identifier of the module, or <see langword="null"/>.</param>
/// <param name="problems">The sink that receives the problem of a shadow attribute that does not evaluate.</param>
/// <returns><see langword="false"/> when a problem was reported.</returns>
internal delegate bool XsltRootShadow(XPathNode root, string? systemId, IProblemSink problems);
