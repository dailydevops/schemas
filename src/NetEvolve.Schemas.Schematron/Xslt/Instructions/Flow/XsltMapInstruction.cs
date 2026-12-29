namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:map</c> (XSLT 3.0 section 22.1.1): the sequence constructor yields maps, and the result is one map with all their entries.
/// </summary>
/// <remarks>
/// <see langword="on-duplicates"/> is an expression that evaluates to a function item, called for every pair of values that share a key; without it a shared key is XTDE3365.
/// Under <c>xslt4</c> (XSLT 4.0 draft) <see langword="select"/> replaces the sequence constructor (XTSE3185 when both are present), and
/// <see langword="duplicates"/> is read as well: a keyword or a function item of arity 2. <see langword="on-duplicates"/> stays accepted
/// next to it, but not together with it.
/// </remarks>
internal sealed class XsltMapInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "map");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        problem = default;
        return TryCompileMap(
            context,
            string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal),
            "xsl:map",
            null,
            out executable
        );
    }

    /// <summary>
    /// Compiles the shared content of <c>xsl:map</c> and <c>xsl:record</c>: <see langword="select"/> or a sequence constructor, and the
    /// handling of duplicate keys. A problem is reported through the context.
    /// </summary>
    /// <param name="context">The compile context.</param>
    /// <param name="xslt4">Whether the binding is <c>xslt4</c>.</param>
    /// <param name="instruction">The element name for messages.</param>
    /// <param name="recordType">The type that the map is coerced to, or <see langword="null"/>.</param>
    /// <param name="executable">The executable when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the element compiled.</returns>
    internal static bool TryCompileMap(
        XsltCompileContext context,
        bool xslt4,
        string instruction,
        XsltSequenceType? recordType,
        out XsltExecutable executable
    )
    {
        executable = null!;
        var element = context.Element;
        QueryExpression? onDuplicates = null;
        var keywords = false;
        var hasDuplicates = xslt4 && XsltElementReader.TryGetAttribute(element, "duplicates", out _);
        var hasOnDuplicates = XsltElementReader.TryGetAttribute(element, "on-duplicates", out var onDuplicatesText);
        if (hasDuplicates && hasOnDuplicates)
        {
            FlowCompile.Report(
                context,
                SchematronDiagnosticCodes.ElementMisplaced,
                $"The {instruction} element has both a duplicates attribute and an on-duplicates attribute.",
                element,
                FlowCompile.MisplacedConstraint
            );
            return false;
        }

        if (hasDuplicates)
        {
            _ = XsltElementReader.TryGetAttribute(element, "duplicates", out onDuplicatesText);
            keywords = true;
            hasOnDuplicates = true;
        }

        if (
            hasOnDuplicates
            && !FlowCompile.TryCompileExpression(
                context,
                onDuplicatesText,
                QueryExpressionKind.FunctionItem,
                out onDuplicates
            )
        )
        {
            return false;
        }

        QueryExpression? select = null;
        XsltBodyExecutable? body = null;
        var slotEnd = 0;
        if (xslt4 && XsltElementReader.TryGetAttribute(element, "select", out var selectText))
        {
            if (HasContent(element.Node.FirstChild))
            {
                FlowCompile.Report(
                    context,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    $"The {instruction} element has either a select attribute or a sequence constructor, not both.",
                    element,
                    "XTSE3185"
                );
                return false;
            }

            if (!FlowCompile.TryCompileExpression(context, selectText, QueryExpressionKind.Value, out select))
            {
                return false;
            }
        }
        else if (!FlowCompile.TryCompileBody(context, element.Node.FirstChild, out body, out slotEnd))
        {
            return false;
        }

        executable = new XsltMapExecutable(
            body,
            select,
            onDuplicates,
            keywords,
            slotEnd,
            XsltElementResolver.LocationOf(element, null),
            recordType,
            instruction
        );
        return true;
    }

    internal static bool HasContent(XmlNode first)
    {
        for (var child = first; !child.IsEmpty; child = child.NextSibling)
        {
            var content =
                child.Kind == XmlNodeKind.Element
                    ? !XsltElementReader.IsXslt(child, "fallback")
                    : child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue);
            if (content)
            {
                return true;
            }
        }

        return false;
    }
}
