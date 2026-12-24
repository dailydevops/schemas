namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using System.Text;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:text</c> (XSLT 2.0 section 11.4.2): its character content, white space included, becomes a text node. Text that is an
/// immediate child of <c>xsl:text</c> is never stripped, so the content is taken as written.
/// </summary>
/// <remarks>
/// Under <c>xslt4</c> the instruction has the content model of <c>xsl:value-of</c>: a <see langword="select"/> attribute or a
/// sequence constructor, never both (XTSE0870), with the <see langword="separator"/> attribute; the white space text nodes of the
/// content are kept (XSLT 4.0 section "The xsl:text and xsl:value-of instructions"). Limitations: <c>disable-output-escaping</c> is
/// read and checked but has no effect, because the package produces no serialized output; the attribute is a hint for a serializer
/// (XSLT 2.0 section 20.2). The same holds for <see langword="cdata"/> (XSLT 4.0).
/// </remarks>
internal sealed class XsltTextInstruction : IXsltInstruction
{
    private static readonly string[] YesNo = ["yes", "no"];

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "text");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var ok = FlowCompile.TryReadChoice(context, element, "disable-output-escaping", "xsl:text", YesNo, out _);
        if (string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal))
        {
            return TryCompileXslt4(context, ok, out executable, out problem);
        }

        var text = new StringBuilder();
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text)
            {
                _ = text.Append(child.StringValue);
            }
            else if (child.Kind == XmlNodeKind.Element)
            {
                FlowCompile.Report(
                    context,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:text element has no content other than text.",
                    new XPathNode(child),
                    FlowCompile.MisplacedConstraint
                );
                ok = false;
            }
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltTextExecutable(text.ToString());
        return true;
    }

    // XSLT 4.0: select or a sequence constructor with the white space kept, joined by the separator.
    private static bool TryCompileXslt4(
        XsltCompileContext context,
        bool ok,
        out XsltExecutable executable,
        out SchematronProblem problem
    )
    {
        executable = null!;
        problem = default;
        var element = context.Element;
        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var selectText);
        var hasContent = HasContent(element);
        ok &= FlowCompile.TryReadCdata(context, element, "xsl:text", out var cdataTemplate);
        ok &= FlowCompile.TryReadTemplate(context, element, "separator", out var separator, out var separatorTemplate);
        if (hasSelect && hasContent)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ElementMisplaced,
                "The xsl:text element has either a select attribute or content, not both.",
                element,
                "XTSE0870"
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
        else if (hasContent)
        {
            ok &= FlowCompile.TryCompileBody(
                context,
                element.Node.FirstChild,
                out body,
                out slotEnd,
                preserveWhitespace: true
            );
        }

        if (!ok)
        {
            return false;
        }

        executable =
            select is null && body is null
                ? new XsltTextExecutable(string.Empty)
                : new XsltValueOfExecutable(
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

    // Element and text children, white space included; a comment or a processing instruction is no content.
    private static bool HasContent(XPathNode element)
    {
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind is XmlNodeKind.Element or XmlNodeKind.Text)
            {
                return true;
            }
        }

        return false;
    }
}
