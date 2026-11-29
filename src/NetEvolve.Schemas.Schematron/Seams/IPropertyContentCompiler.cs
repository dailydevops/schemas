namespace NetEvolve.Schemas.Schematron.Seams;

using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Compiles an XSLT element in the content of a property into <see cref="IPropertyContent"/>, in the scope of the rule that refers to the
/// property (#855). The assertion compiler knows only this seam, so it stays free of the XSLT folders.
/// </summary>
internal interface IPropertyContentCompiler
{
    /// <summary>Compiles one XSLT instruction of a property.</summary>
    /// <param name="element">The XSLT element, as the parser kept it.</param>
    /// <param name="scope">The scope of the rule, which holds the variables the instruction reads.</param>
    /// <param name="problems">Receives every problem.</param>
    /// <param name="content">The compiled content when the result is <see langword="true"/>.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    bool TryCompile(XPathNode element, QueryStaticScope scope, IProblemSink problems, out IPropertyContent content);
}
