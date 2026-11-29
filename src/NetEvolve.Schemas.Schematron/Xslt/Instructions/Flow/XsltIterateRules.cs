namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// The static rules that <c>xsl:break</c> and <c>xsl:next-iteration</c> share (XSLT 3.0 section 8.1): the instruction must sit in tail
/// position of the sequence constructor of <c>xsl:iterate</c>, that is, nothing may follow it in its body, directly or through the
/// <c>xsl:if</c>, <c>xsl:when</c>, and <c>xsl:otherwise</c> branches and <c>xsl:choose</c> that contain it (XTSE3120).
/// </summary>
internal static class XsltIterateRules
{
    internal const string TailConstraint = "XTSE3120";
    internal const string NoParameterConstraint = "XTSE3130";

    /// <summary>Finds the <c>xsl:iterate</c> an instruction is in tail position of; a misplacement is reported.</summary>
    /// <param name="context">The compile context of the instruction.</param>
    /// <param name="elementName">The element as written in a message, such as <c>xsl:break</c>.</param>
    /// <param name="iterate">The <c>xsl:iterate</c> element when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the instruction is in tail position of an <c>xsl:iterate</c>.</returns>
    internal static bool TryFindIterate(XsltCompileContext context, string elementName, out XmlNode iterate)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(elementName);

        if (TryFind(context.Element.Node, out iterate))
        {
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.ElementMisplaced,
            $"The {elementName} element must be in tail position of the sequence constructor of an xsl:iterate element.",
            context.Element,
            TailConstraint
        );
        return false;
    }

    private static bool TryFind(XmlNode node, out XmlNode iterate)
    {
        iterate = default;
        var current = node;
        while (true)
        {
            var parent = current.Parent;
            if (parent.IsEmpty || parent.Kind != XmlNodeKind.Element)
            {
                return false;
            }

            // The branches of xsl:choose are alternatives, so only the xsl:choose itself must be last.
            var isBranch = XsltElementReader.IsXslt(current, "when") || XsltElementReader.IsXslt(current, "otherwise");
            if (!isBranch && HasFollowingContent(current))
            {
                return false;
            }

            if (XsltElementReader.IsXslt(parent, "iterate"))
            {
                iterate = parent;
                return true;
            }

            if (
                !XsltElementReader.IsXslt(parent, "if")
                && !XsltElementReader.IsXslt(parent, "when")
                && !XsltElementReader.IsXslt(parent, "otherwise")
                && !XsltElementReader.IsXslt(parent, "choose")
            )
            {
                return false;
            }

            current = parent;
        }
    }

    private static bool HasFollowingContent(XmlNode node)
    {
        for (var next = node.NextSibling; !next.IsEmpty; next = next.NextSibling)
        {
            if (
                (next.Kind == XmlNodeKind.Element && !XsltElementReader.IsXslt(next, "fallback"))
                || (next.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(next.StringValue))
            )
            {
                return true;
            }
        }

        return false;
    }
}
