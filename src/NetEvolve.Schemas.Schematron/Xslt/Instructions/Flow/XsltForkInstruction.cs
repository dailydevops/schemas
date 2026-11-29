namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:fork</c> (XSLT 3.0 section 18.2): <c>xsl:fallback</c> elements and branches that are all <c>xsl:sequence</c> or all
/// <c>xsl:for-each-group</c> (XTSE0010 otherwise, and at least one branch). The instruction exists for streaming; without streaming
/// the branches run in document order and their results are concatenated, as in a sequence constructor.
/// </summary>
internal sealed class XsltForkInstruction : IXsltInstruction
{
    private const string FallbackLocalName = "fallback";
    private const string SequenceLocalName = "sequence";
    private const string GroupLocalName = "for-each-group";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "fork");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        problem = default;
        executable = null!;
        var first = context.Element.Node.FirstChild;
        if (!TryValidate(context, first) || !FlowCompile.TryCompileBody(context, first, out var body, out var slotEnd))
        {
            return false;
        }

        executable = new XsltFallbackExecutable(body, slotEnd);
        return true;
    }

    private static bool TryValidate(XsltCompileContext context, XmlNode first)
    {
        var sequences = 0;
        var groups = 0;
        var valid = true;
        for (var child = first; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element)
            {
                if (XsltElementReader.IsXslt(child, SequenceLocalName))
                {
                    sequences++;
                }
                else if (XsltElementReader.IsXslt(child, GroupLocalName))
                {
                    groups++;
                }
                else
                {
                    valid &= XsltElementReader.IsXslt(child, FallbackLocalName);
                }
            }
            else if (child.Kind == XmlNodeKind.Text)
            {
                valid &= XsltElementReader.IsWhitespace(child.StringValue);
            }
        }

        if (valid && sequences + groups > 0 && (sequences == 0 || groups == 0))
        {
            return true;
        }

        FlowCompile.Report(
            context,
            SchematronDiagnosticCodes.ElementMisplaced,
            "The xsl:fork element must contain xsl:fallback elements and either xsl:sequence branches only or xsl:for-each-group branches only, with at least one branch.",
            context.Element,
            FlowCompile.MisplacedConstraint
        );
        return false;
    }
}
