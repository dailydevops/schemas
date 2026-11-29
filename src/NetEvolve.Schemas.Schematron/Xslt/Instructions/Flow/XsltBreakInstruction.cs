namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:break</c> (XSLT 3.0 section 8.1): ends the enclosing <c>xsl:iterate</c> and contributes its <see langword="select"/> value
/// or its sequence constructor to the result. It must be in tail position of the body of <c>xsl:iterate</c> (XTSE3120).
/// </summary>
internal sealed class XsltBreakInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "break");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        problem = default;
        executable = null!;
        var element = context.Element;
        var ok = XsltIterateRules.TryFindIterate(context, "xsl:break", out _);
        QueryExpression? select = null;
        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var text);
        if (hasSelect)
        {
            ok &= FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Value, out select);
            if (XsltVariableInstruction.HasContent(element))
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "An xsl:break element has either a select attribute or content, not both.",
                    element,
                    "XTSE3185"
                );
                ok = false;
            }
        }

        var slotEnd = context.Scope.VariableNames.Count;
        XsltBodyExecutable? body = null;
        if (!hasSelect)
        {
            ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out body, out slotEnd);
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltBreakExecutable(select, body, slotEnd);
        return true;
    }
}
