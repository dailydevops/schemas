namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.AttributeSets;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:copy</c> (XSLT 2.0 section 11.9.1): a shallow copy of the context item, or under <c>xslt3</c> and <c>xslt4</c> of the item
/// of its <see langword="select"/> attribute (XSLT 3.0 section 11.9.1). An element or document node gets the content of the
/// sequence constructor (an element also the namespace nodes of the source); an attribute, namespace, text, comment, or processing
/// instruction node is copied as it is, and an atomic value is returned, without running the content.
/// </summary>
/// <remarks>
/// Under <c>xslt4</c> a JNode is copied too (#2916): the content builds the array or the map of the copy, and a leaf is copied with its
/// value. Limitation: a JNode whose value is a sequence of two or more items is the unsupported construct error.
/// <c>copy-namespaces="no"</c> leaves the namespace nodes of the source out (only the namespaces that the names need are declared), and
/// <c>inherit-namespaces="no"</c> keeps the element children of the copy from inheriting its namespace nodes. Limitations: <c>type</c>
/// and <c>validation</c> (#23) are the unsupported construct error. The attribute sets of <c>use-attribute-sets</c> (#34) apply to a copied element only.
/// </remarks>
internal sealed class XsltCopyInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "copy");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var ok = ConstructionCompile.CheckUnsupported(context, element, "xsl:copy", "validation", "type");
        _ = XsltElementReader.TryGetAttribute(element, "use-attribute-sets", out var used);
        ok &= XsltAttributeSetUse.TryCompile(context, used, out var sets, out var setsEnd);
        ok &= ConstructionCompile.TryReadSwitch(context, element, "copy-namespaces", "xsl:copy", out var copy);
        ok &= ConstructionCompile.TryReadSwitch(context, element, "inherit-namespaces", "xsl:copy", out var inherit);
        ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out var body, out var slotEnd);

        // XSLT 2.0 has no select attribute on xsl:copy.
        QueryExpression? select = null;
        if (
            QueryBindingNames.IsXslt3OrLater(context.Binding?.Name)
            && XsltElementReader.TryGetAttribute(element, "select", out var text)
        )
        {
            ok &= FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Value, out select);
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltCopyExecutable(
            body,
            XsltElementResolver.LocationOf(element, null),
            Math.Max(slotEnd, setsEnd),
            sets,
            copy,
            inherit,
            select
        );
        return true;
    }
}
