namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:map-entry</c> (XSLT 3.0 section 22.1.2): a map of one entry; <see langword="key"/> is an expression, the value is <see langword="select"/> or the
/// sequence constructor (XTSE3280 when both are given; neither is an empty value).
/// </summary>
/// <remarks>The key is atomized and must give one atomic item (XPTY0004 otherwise).</remarks>
internal sealed class XsltMapEntryInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "map-entry");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        if (!XsltElementReader.TryGetAttribute(element, "key", out var keyText))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:map-entry element has no key attribute.",
                element
            );
            return false;
        }

        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var selectText);
        if (hasSelect && XsltVariableInstruction.HasContent(element))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ElementMisplaced,
                "The xsl:map-entry element has either a select attribute or content, not both.",
                element,
                "XTSE3280"
            );
            return false;
        }

        var ok = FlowCompile.TryCompileExpression(
            context,
            $"data(({keyText}))",
            QueryExpressionKind.Value,
            out var key
        );
        // The key as written, to tell a JNode from an atomic value before data() atomizes it (decision 4 of #3011: a JNode is no map key).
        ok &= FlowCompile.TryCompileExpression(context, $"({keyText})", QueryExpressionKind.Value, out var rawKey);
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

        executable = new XsltMapEntryExecutable(
            rawKey!,
            key!,
            select,
            body,
            slotEnd,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }
}
