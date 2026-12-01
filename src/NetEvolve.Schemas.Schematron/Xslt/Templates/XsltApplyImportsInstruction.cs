namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:apply-imports</c> (XSLT 2.0 section 6.6, #17): the content is <c>xsl:with-param</c> elements. The instruction runs at run time
/// against the current template rule, so it compiles without a lookup.
/// </summary>
/// <remarks>
/// Limitation: <see langword="use-when"/> on an <c>xsl:with-param</c> is not honored.
/// </remarks>
internal sealed class XsltApplyImportsInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "apply-imports");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var ok = true;
        var names = new List<string>(context.Scope.VariableNames);
        var arguments = new List<XsltCallArgument>();
        for (var child = context.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, "with-param"))
            {
                ok &= XsltCallTemplateInstruction.TryReadArgument(context, new XPathNode(child), names, arguments);
            }
            else if (
                child.Kind == XmlNodeKind.Element
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The only children that xsl:apply-imports allows are xsl:with-param elements.",
                    child.Kind == XmlNodeKind.Element ? new XPathNode(child) : context.Element,
                    "XTSE0010"
                );
                ok = false;
            }
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltApplyImportsExecutable(
            arguments.ToArray(),
            names.Count,
            XsltElementResolver.LocationOf(context.Element, null)
        );
        return true;
    }
}
