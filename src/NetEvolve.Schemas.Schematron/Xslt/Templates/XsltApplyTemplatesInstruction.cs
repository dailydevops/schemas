namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:apply-templates</c> (XSLT 2.0 section 6.4, #13): an optional <see langword="select"/> that defaults to <c>child::node()</c>.
/// This is the minimal form that makes the matching templates observable; the <see langword="mode"/> attribute, <c>xsl:sort</c>, and
/// <c>xsl:with-param</c> are the unsupported construct error until #14 and #16.
/// </summary>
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
        var ok = CheckForm(context);
        var text = XsltElementReader.TryGetAttribute(element, "select", out var written) ? written : DefaultSelect;
        ok &= FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Value, out var select);
        if (!ok)
        {
            return false;
        }

        executable = new XsltApplyTemplatesExecutable(
            select,
            context.Scope.VariableNames.Count,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }

    private static bool CheckForm(XsltCompileContext context)
    {
        var element = context.Element;
        var ok = true;
        if (XsltElementReader.TryGetAttribute(element, "mode", out _))
        {
            Report(context, "The mode attribute of xsl:apply-templates is not supported; only the default mode is.");
            ok = false;
        }

        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element)
            {
                var node = new XPathNode(child);
                if (XsltElementReader.IsXslt(child, "sort") || XsltElementReader.IsXslt(child, "with-param"))
                {
                    var which = XsltElementReader.IsXslt(child, "sort") ? "xsl:sort" : "xsl:with-param";
                    Report(context, $"The {which} child of xsl:apply-templates is not supported.", node);
                }
                else
                {
                    XsltProblems.Report(
                        context.Problems,
                        SchematronDiagnosticCodes.ElementMisplaced,
                        "The only children that xsl:apply-templates allows are xsl:sort and xsl:with-param elements.",
                        node,
                        "XTSE0010"
                    );
                }

                ok = false;
            }
            else if (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:apply-templates element has character data as a child.",
                    element,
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
