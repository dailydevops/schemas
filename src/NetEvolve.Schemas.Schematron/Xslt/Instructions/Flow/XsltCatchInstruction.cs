namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:catch</c> (XSLT 3.0 section 8.3): a handler of <c>xsl:try</c>. It is a structural child, registered for
/// <see cref="XsltPosition.Child"/>, so it is misplaced everywhere else; <c>xsl:try</c> reads it directly.
/// </summary>
internal sealed class XsltCatchInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "catch");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Child;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        problem = default;
        executable = null!;
        FlowCompile.Report(
            context,
            SchematronDiagnosticCodes.ElementMisplaced,
            "The xsl:catch element is only allowed as a child of xsl:try.",
            context.Element,
            FlowCompile.MisplacedConstraint
        );
        return false;
    }
}
