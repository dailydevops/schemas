namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:with-param</c> (XSLT 2.0 section 10.1.1): a structural child of <c>xsl:call-template</c> and <c>xsl:apply-templates</c>, registered for
/// <see cref="XsltPosition.Child"/>; those instructions read it directly. It is misplaced everywhere else.
/// </summary>
internal sealed class XsltWithParamInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "with-param");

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
            "The xsl:with-param element is allowed only as a child of xsl:call-template or xsl:apply-templates.",
            context.Element,
            "XTSE0010"
        );
        return false;
    }
}
