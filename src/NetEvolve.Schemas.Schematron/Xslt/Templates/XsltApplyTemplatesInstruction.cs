namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:apply-templates</c> (XSLT 2.0 section 6.4, #13, #14): an optional <see langword="select"/> that defaults to
/// <c>child::node()</c>, the <c>xsl:sort</c> elements, and the <c>xsl:with-param</c> elements. The <see langword="mode"/> attribute is
/// a mode name, <c>#default</c>, or <c>#current</c> (#16).
/// </summary>
/// <remarks>
/// Limitation: the <c>xsl:sort</c> elements must come before the <c>xsl:with-param</c> elements, and <see langword="use-when"/> on
/// an <c>xsl:with-param</c> is not honored.
/// </remarks>
internal sealed class XsltApplyTemplatesInstruction : IXsltInstruction
{
    private const string DefaultSelect = "child::node()";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "apply-templates");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var ok = true;
        ok &= XsltModes.TryReadApplyMode(context, out var mode);

        var text = XsltElementReader.TryGetAttribute(element, "select", out var written) ? written : DefaultSelect;
        ok &= FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Value, out var select);
        string? separator = null;
        AttributeValueTemplate? separatorTemplate = null;
        if (string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal))
        {
            ok &= FlowCompile.TryReadTemplate(context, element, "separator", out separator, out separatorTemplate);
        }

        var keys = new List<XsltSortKey>();
        ok &= XsltSortInstruction.TryReadKeys(context, keys, out var first);
        var names = new List<string>(context.Scope.VariableNames);
        var arguments = new List<XsltCallArgument>();
        ok &= ReadArguments(context, first, names, arguments);
        if (!ok)
        {
            return false;
        }

        var sorts = keys.ToArray();
        executable = new XsltApplyTemplatesExecutable(
            select,
            sorts,
            arguments.ToArray(),
            XsltSortKey.MaxSlotEnd(sorts, names.Count),
            XsltElementResolver.LocationOf(element, null),
            mode,
            separator,
            separatorTemplate
        );
        return true;
    }

    // The content after the sort keys is xsl:with-param elements; the value of each is a scratch slot of the scope of the instruction.
    private static bool ReadArguments(
        XsltCompileContext context,
        XmlNode first,
        List<string> names,
        List<XsltCallArgument> arguments
    )
    {
        var ok = true;
        for (var child = first; !child.IsEmpty; child = child.NextSibling)
        {
            var node = new XPathNode(child);
            if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, "with-param"))
            {
                ok &= XsltCallTemplateInstruction.TryReadArgument(context, node, names, arguments);
            }
            else if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, "sort"))
            {
                Report(
                    context,
                    "An xsl:sort child after an xsl:with-param child of xsl:apply-templates is not supported.",
                    node
                );
                ok = false;
            }
            else if (child.Kind == XmlNodeKind.Element)
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The only children that xsl:apply-templates allows are xsl:sort and xsl:with-param elements.",
                    node,
                    "XTSE0010"
                );
                ok = false;
            }
            else if (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:apply-templates element has character data as a child.",
                    context.Element,
                    "XTSE0010"
                );
                ok = false;
            }
        }

        return ok;
    }

    private static void Report(XsltCompileContext context, string message, XPathNode? at = null) =>
        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.XsltUnsupported,
            message,
            at ?? context.Element
        );
}
