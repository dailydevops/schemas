namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:map</c> (XSLT 3.0 section 22.1.1): the sequence constructor yields maps, and the result is one map with all their entries.
/// </summary>
/// <remarks><see langword="on-duplicates"/> is an expression that evaluates to a function item, called for every pair of values that share a key; without it a shared key is XTDE3365.</remarks>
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

        executable = null!;
        problem = default;
        QueryExpression? onDuplicates = null;
        if (
            XsltElementReader.TryGetAttribute(context.Element, "on-duplicates", out var onDuplicatesText)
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

        if (!FlowCompile.TryCompileBody(context, context.Element.Node.FirstChild, out var body, out var slotEnd))
        {
            return false;
        }

        executable = new XsltMapExecutable(
            body,
            onDuplicates,
            slotEnd,
            XsltElementResolver.LocationOf(context.Element, null)
        );
        return true;
    }
}
