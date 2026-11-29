namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The character data of a sequence constructor (XSLT 2.0 section 5.7.1), the entry of <see cref="XsltSyntheticElement.TextNode"/>: a
/// text node of the stylesheet creates a text node with the same value. The context element is the text node. White space only
/// text is stripped by the sequence constructor before it gets here. Where <c>expand-text</c> is <c>yes</c> (XSLT 3.0 section
/// 5.6.2, #26), the text is a text value template and shares the parser of the attribute value templates.
/// </summary>
/// <remarks>
/// <c>expand-text</c> is read on XSLT elements and as <c>xsl:expand-text</c> on literal result elements; the nearest ancestor-or-self
/// that has it decides. It never applies to the elements of the Schematron namespace, and the content of <c>xsl:text</c> is not a
/// text value template.
/// </remarks>
internal sealed class XsltLiteralTextInstruction : IXsltInstruction
{
    private const string ExpandText = "expand-text";

    /// <inheritdoc />
    public XPathQName Name => default;

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var node = context.Element.Node;
        var parent = new XPathNode(node.Parent);
        if (!TryIsExpanding(context, parent, out var expanding))
        {
            return false;
        }

        if (!expanding)
        {
            executable = new XsltTextExecutable(node.StringValue);
            return true;
        }

        if (!AttributeValueTemplate.TryCompile(context, parent, string.Empty, node.StringValue, out var template))
        {
            return false;
        }

        executable = template.Constant is { } constant
            ? new XsltTextExecutable(constant)
            : new XsltTextValueExecutable(template, XsltElementResolver.LocationOf(parent, null));
        return true;
    }

    // The nearest ancestor-or-self with expand-text decides; none means no.
    private static bool TryIsExpanding(XsltCompileContext context, XPathNode element, out bool expanding)
    {
        expanding = false;
        for (var node = element; node.Kind == XdmNodeKind.Element; node = new XPathNode(node.Node.Parent))
        {
            if (!XsltUseWhen.TryGetStandardAttribute(node, ExpandText, out var raw))
            {
                continue;
            }

            var value = raw.Trim();
            switch (value)
            {
                case "yes" or "true" or "1":
                    expanding = true;
                    return true;
                case "no" or "false" or "0":
                    return true;
                default:
                    XsltProblems.Report(
                        context.Problems,
                        SchematronDiagnosticCodes.AttributeInvalid,
                        $"The value '{value}' of the attribute 'expand-text' is not a boolean.",
                        node,
                        "XTSE0020"
                    );
                    return false;
            }
        }

        return true;
    }
}
