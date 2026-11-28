namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:perform-sort</c> (XSLT 3.0 section 13.2): the <c>xsl:sort</c> elements that form the sort key specification, then either
/// a <see langword="select"/> attribute with no further content (<c>xsl:fallback</c> aside, XTSE1040) or a sequence constructor whose
/// result is the sequence to sort. At least one <c>xsl:sort</c> is required (XTSE0010). The sorted sequence is the result.
/// </summary>
internal sealed class XsltPerformSortInstruction : IXsltInstruction
{
    private const string FallbackLocalName = "fallback";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "perform-sort");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        QueryExpression? select = null;
        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var text);
        var ok = !hasSelect || FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Value, out select);

        var keys = new List<XsltSortKey>();
        ok &= XsltSortInstruction.TryReadKeys(context, keys, out var first);
        if (keys.Count == 0 && ok)
        {
            FlowCompile.Report(
                context,
                SchematronDiagnosticCodes.ElementMisplaced,
                "The xsl:perform-sort element has no xsl:sort child.",
                element,
                FlowCompile.MisplacedConstraint
            );
            ok = false;
        }

        XsltBodyExecutable? body = null;
        var slotEnd = 0;
        if (hasSelect)
        {
            ok &= TryRejectContent(context, first);
        }
        else
        {
            ok &= FlowCompile.TryCompileBody(context, first, out body, out slotEnd);
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltPerformSortExecutable(
            select,
            keys.ToArray(),
            body,
            slotEnd,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }

    // With a select attribute the only content after the sort keys is xsl:fallback and white space.
    private static bool TryRejectContent(XsltCompileContext context, XmlNode first)
    {
        for (var child = first; !child.IsEmpty; child = child.NextSibling)
        {
            var allowed =
                child.Kind == XmlNodeKind.Element
                    ? XsltElementReader.IsXslt(child, FallbackLocalName)
                    : child.Kind != XmlNodeKind.Text || XsltElementReader.IsWhitespace(child.StringValue);
            if (!allowed)
            {
                FlowCompile.Report(
                    context,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "An xsl:perform-sort element has either a select attribute or a sequence constructor, not both.",
                    context.Element,
                    "XTSE1040"
                );
                return false;
            }
        }

        return true;
    }
}
