namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:on-empty</c> and <c>xsl:on-non-empty</c> (XSLT 3.0 sections 8.4.2 and 8.4.3): an optional <see langword="select"/> or a sequence
/// constructor, not both (XTSE3185). The rule that <c>xsl:on-empty</c> comes last and only once is checked by the sequence constructor.
/// </summary>
internal sealed class XsltOnEmptyInstruction : IXsltInstruction
{
    private const string FallbackLocalName = "fallback";

    private readonly bool _isOnEmpty;
    private readonly string _local;

    internal XsltOnEmptyInstruction(bool isOnEmpty)
    {
        _isOnEmpty = isOnEmpty;
        _local = isOnEmpty ? "on-empty" : "on-non-empty";
        Name = new(XsltInstructionRegistry.Namespace, _local);
    }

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
        QueryExpression? select = null;
        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var text);
        var ok = !hasSelect || FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Value, out select);
        if (hasSelect && HasContent(element.Node.FirstChild))
        {
            FlowCompile.Report(
                context,
                SchematronDiagnosticCodes.ElementMisplaced,
                $"The xsl:{_local} element has either a select attribute or a sequence constructor, not both.",
                element,
                "XTSE3185"
            );
            return false;
        }

        XsltBodyExecutable? body = null;
        var slotEnd = 0;
        if (!hasSelect)
        {
            ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out body, out slotEnd);
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltOnEmptyExecutable(
            _isOnEmpty,
            select,
            body,
            slotEnd,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }

    private static bool HasContent(XmlNode first)
    {
        for (var child = first; !child.IsEmpty; child = child.NextSibling)
        {
            var content =
                child.Kind == XmlNodeKind.Element
                    ? !XsltElementReader.IsXslt(child, FallbackLocalName)
                    : child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue);
            if (content)
            {
                return true;
            }
        }

        return false;
    }
}
