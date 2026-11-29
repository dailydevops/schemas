namespace NetEvolve.Schemas.Schematron.Seams;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The attribute sets of a stylesheet as an instruction sees them while it compiles (XSLT 2.0 section 7.1, #34): it expands the names
/// of a <c>use-attribute-sets</c> attribute into the attributes that the sets declare, merged by import precedence.
/// </summary>
internal interface IXsltAttributeSets
{
    /// <summary>Expands a list of attribute set names into one body of <c>xsl:attribute</c> instructions, in the order they take effect.</summary>
    /// <param name="instruction">The element that holds the <c>use-attribute-sets</c> attribute; it binds the prefixes and locates a problem.</param>
    /// <param name="useAttributeSets">The value of the attribute: whitespace-separated QNames.</param>
    /// <param name="names">The visible variable names, slot by slot; the slots that the attributes take are appended.</param>
    /// <param name="problems">The sink of the problems, located at the instruction or at the attribute that failed.</param>
    /// <param name="own">The key of the set whose declaration is checked, or <see langword="null"/> for an instruction.</param>
    /// <param name="body">The compiled attributes when the result is <see langword="true"/>.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    bool TryCompile(
        XPathNode instruction,
        string useAttributeSets,
        List<string> names,
        IProblemSink problems,
        string? own,
        out XsltExecutable body
    );
}
