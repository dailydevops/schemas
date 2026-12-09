namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.ResultDocument;

using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The registration file of the result document folder. The shared catalog does not hold <c>xsl:result-document</c>, because a
/// validation run has no output (#32); a <c>fn:transform</c> run puts the instruction in front of its registry with <see cref="Wrap"/>.
/// </summary>
internal static class Registration
{
    /// <summary>Adds <c>xsl:result-document</c> to a registry.</summary>
    /// <param name="inner">The registry of the build.</param>
    /// <returns>The registry that also knows the instruction.</returns>
    internal static IXsltInstructionRegistry Wrap(IXsltInstructionRegistry inner) =>
        new XsltResultDocumentRegistry(inner);
}
