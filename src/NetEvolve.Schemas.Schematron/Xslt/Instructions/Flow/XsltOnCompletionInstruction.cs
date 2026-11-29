namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:on-completion</c> (XSLT 3.0 section 8.1): a structural child of <c>xsl:iterate</c>, registered for
/// <see cref="XsltPosition.Child"/>; <c>xsl:iterate</c> reads it directly. It is misplaced everywhere else.
/// </summary>
internal sealed class XsltOnCompletionInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "on-completion");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Child;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        problem = default;
        executable = null!;
        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.ElementMisplaced,
            "The xsl:on-completion element is allowed only as a child of xsl:iterate, after its xsl:param elements.",
            context.Element,
            FlowCompile.MisplacedConstraint
        );
        return false;
    }
}
