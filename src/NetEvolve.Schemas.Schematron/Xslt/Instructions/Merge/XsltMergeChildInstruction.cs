namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Merge;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:merge-source</c>, <c>xsl:merge-key</c>, and <c>xsl:merge-action</c> (XSLT 3.0 section 15): structural children of
/// <c>xsl:merge</c>, registered for <see cref="XsltPosition.Child"/> so that they are misplaced everywhere else. <c>xsl:merge</c> reads
/// them directly, so compiling one on its own is always a misplacement.
/// </summary>
internal sealed class XsltMergeChildInstruction : IXsltInstruction
{
    private readonly string _localName;

    internal XsltMergeChildInstruction(string localName)
    {
        _localName = localName;
        Name = new(XsltInstructionRegistry.Namespace, localName);
    }

    /// <inheritdoc />
    public XPathQName Name { get; }

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Child;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
        // The resolver reports a child outside of xsl:merge as misplaced before it compiles it, and xsl:merge reads its children itself.
        =>
        throw new InvalidOperationException($"The xsl:{_localName} element is compiled by xsl:merge only.");
}
