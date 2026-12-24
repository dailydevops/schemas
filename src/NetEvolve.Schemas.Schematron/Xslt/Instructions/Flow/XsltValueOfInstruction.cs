namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:value-of</c> (XSLT 2.0 section 11.4.3): the string value of its <see langword="select"/> expression or of its content,
/// with the items joined by the separator, becomes text in the sink. The default separator is one space for <see langword="select"/>
/// and the empty string for content.
/// </summary>
/// <remarks>
/// Limitations: the first-item-only behavior of backwards compatible mode is not implemented, the instruction always follows XSLT
/// 2.0 (#298); <c>disable-output-escaping</c> is not supported and not read.
/// </remarks>
internal sealed class XsltValueOfInstruction : IXsltInstruction
{
    private const string ContentConstraint = "XTSE0870";

    /// <summary>Initializes a new instance of the <see cref="XsltValueOfInstruction"/> class for <c>xsl:value-of</c>.</summary>
    internal XsltValueOfInstruction()
        : this(new XPathQName(XsltInstructionRegistry.Namespace, "value-of")) { }

    /// <summary>Initializes a new instance of the <see cref="XsltValueOfInstruction"/> class under a name; the Schematron <c>value-of</c> uses it (#1594).</summary>
    /// <param name="name">The expanded name of the element.</param>
    internal XsltValueOfInstruction(XPathQName name) => Name = name;

    /// <inheritdoc />
    public XPathQName Name { get; }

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
        var hasContent = XsltVariableInstruction.HasContent(element);
        var ok = FlowCompile.TryReadTemplate(
            context,
            element,
            "separator",
            out var separator,
            out var separatorTemplate
        );
        var xslt4 = string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal);
        AttributeValueTemplate? cdataTemplate = null;
        if (xslt4)
        {
            ok &= FlowCompile.TryReadCdata(context, element, "xsl:value-of", out cdataTemplate);
        }

        // XSLT 4.0: neither a select attribute nor content gives a zero-length text node.
        if (xslt4 && !hasSelect && !hasContent)
        {
            if (!ok)
            {
                return false;
            }

            executable = new XsltTextExecutable(string.Empty);
            return true;
        }

        if (hasSelect == hasContent)
        {
            XsltProblems.Report(
                context.Problems,
                hasSelect ? SchematronDiagnosticCodes.ElementMisplaced : SchematronDiagnosticCodes.AttributeMissing,
                hasSelect
                    ? "The xsl:value-of element has either a select attribute or content, not both."
                    : "The xsl:value-of element has neither a select attribute nor content.",
                element,
                ContentConstraint
            );
            return false;
        }

        QueryExpression? select = null;
        XsltBodyExecutable? body = null;
        var slotEnd = context.Scope.VariableNames.Count;
        if (hasSelect)
        {
            ok &= FlowCompile.TryCompileExpression(context, selectText, QueryExpressionKind.Value, out select);
        }
        else
        {
            ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out body, out slotEnd);
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltValueOfExecutable(
            select,
            body,
            separator ?? (hasSelect ? " " : string.Empty),
            separatorTemplate,
            XsltElementResolver.LocationOf(element, null),
            slotEnd,
            cdataTemplate
        );
        return true;
    }
}
