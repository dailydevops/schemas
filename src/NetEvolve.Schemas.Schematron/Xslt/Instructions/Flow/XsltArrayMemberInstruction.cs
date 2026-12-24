namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:array-member</c> (XSLT 4.0 draft, section "Array Construction"): one member of the array that <c>xsl:array</c> builds, the
/// value of <see langword="select"/> or of the sequence constructor (XTSE3185 when both are given).
/// </summary>
/// <remarks>
/// Limitation: the draft returns a JNode, which no XSLT instruction produces yet (slice 6 of #3011), so the instruction is only valid below <c>xsl:array</c>,
/// through the instructions that pass their items on (<c>xsl:if</c>, <c>xsl:choose</c>, <c>xsl:for-each</c>, <c>xsl:for-each-group</c>,
/// <c>xsl:iterate</c>, <c>xsl:try</c>, and the conditional-content instructions); anywhere else it is XTSE0010.
/// </remarks>
internal sealed class XsltArrayMemberInstruction : IXsltXslt4Instruction
{
    private static readonly string[] PassThrough =
    [
        "if",
        "choose",
        "when",
        "otherwise",
        "for-each",
        "for-each-group",
        "iterate",
        "on-completion",
        "try",
        "catch",
        "where-populated",
        "on-empty",
        "on-non-empty",
    ];

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "array-member");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        if (!IsBelowArray(element))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ElementMisplaced,
                "The xsl:array-member element is only allowed inside xsl:array.",
                element,
                FlowCompile.MisplacedConstraint
            );
            return false;
        }

        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var selectText);
        if (hasSelect && XsltVariableInstruction.HasContent(element))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ElementMisplaced,
                "The xsl:array-member element has either a select attribute or content, not both.",
                element,
                "XTSE3185"
            );
            return false;
        }

        QueryExpression? select = null;
        XsltBodyExecutable? body = null;
        var slotEnd = context.Scope.VariableNames.Count;
        var ok = true;
        if (hasSelect)
        {
            ok = FlowCompile.TryCompileExpression(context, selectText, QueryExpressionKind.Value, out select);
        }
        else if (XsltVariableInstruction.HasContent(element))
        {
            ok = FlowCompile.TryCompileBody(context, element.Node.FirstChild, out body, out slotEnd);
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltArrayMemberExecutable(
            select,
            body,
            slotEnd,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }

    private static bool IsBelowArray(XPathNode element)
    {
        var names = element.Tree!.Names;
        for (var node = element.Node.Parent; !node.IsEmpty && node.Kind == XmlNodeKind.Element; node = node.Parent)
        {
            if (
                !string.Equals(
                    names.GetString(node.Name.NamespaceUri),
                    XsltInstructionRegistry.Namespace,
                    StringComparison.Ordinal
                )
            )
            {
                return false;
            }

            var local = names.GetString(node.Name.Local);
            if (string.Equals(local, "array", StringComparison.Ordinal))
            {
                return true;
            }

            if (Array.IndexOf(PassThrough, local) < 0)
            {
                return false;
            }
        }

        return false;
    }
}
