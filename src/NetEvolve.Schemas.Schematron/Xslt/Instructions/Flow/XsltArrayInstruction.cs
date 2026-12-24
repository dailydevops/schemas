namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:array</c> (XSLT 4.0 draft, section "Array Construction"): an array with one member per item of <see langword="select"/> or
/// of the sequence constructor, or, with <see langword="for-each"/>, one member per item of that sequence (the value of the
/// <see langword="select"/> or of the constructor with that item as the focus). XTSE3185 when both a select and content are given.
/// </summary>
/// <remarks>Limitation: no instruction produces a JNode yet (slice 6 of #3011), so a member comes from <c>xsl:array-member</c> or a plain item; a JNode is never produced or read.</remarks>
internal sealed class XsltArrayInstruction : IXsltXslt4Instruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "array");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var selectText);
        if (hasSelect && XsltVariableInstruction.HasContent(element))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ElementMisplaced,
                "The xsl:array element has either a select attribute or content, not both.",
                element,
                "XTSE3185"
            );
            return false;
        }

        var ok = true;
        QueryExpression? forEach = null;
        if (XsltElementReader.TryGetAttribute(element, "for-each", out var forEachText))
        {
            ok = FlowCompile.TryCompileExpression(context, forEachText, QueryExpressionKind.Value, out forEach);
        }

        QueryExpression? select = null;
        XsltBodyExecutable? body = null;
        var slotEnd = context.Scope.VariableNames.Count;
        if (hasSelect)
        {
            ok &= FlowCompile.TryCompileExpression(context, selectText, QueryExpressionKind.Value, out select);
        }
        else if (XsltVariableInstruction.HasContent(element))
        {
            ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out body, out slotEnd);
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltArrayExecutable(
            forEach,
            select,
            body,
            slotEnd,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }
}
