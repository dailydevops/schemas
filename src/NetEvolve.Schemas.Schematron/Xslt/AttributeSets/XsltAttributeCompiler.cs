namespace NetEvolve.Schemas.Schematron.Xslt.AttributeSets;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Compiles one <c>xsl:attribute</c> child of an attribute set in the module that holds the set. The compiler of the schema owns the
/// scope and the binding, so it supplies this step.
/// </summary>
/// <param name="attribute">The <c>xsl:attribute</c> element.</param>
/// <param name="systemId">The system identifier of the module that holds the set.</param>
/// <param name="owner">The owner of the module that holds the set: the principal module (empty) or the used package whose names the attribute resolves.</param>
/// <param name="names">The visible variable names of the instruction that uses the set, slot by slot.</param>
/// <param name="problems">The sink of the problems.</param>
/// <param name="executable">The executable, or <see langword="null"/> when a false <c>use-when</c> removed the element.</param>
/// <returns><see langword="false"/> when a problem was reported.</returns>
internal delegate bool XsltAttributeCompiler(
    XPathNode attribute,
    string? systemId,
    string owner,
    List<string> names,
    IProblemSink problems,
    out XsltExecutable? executable
);
