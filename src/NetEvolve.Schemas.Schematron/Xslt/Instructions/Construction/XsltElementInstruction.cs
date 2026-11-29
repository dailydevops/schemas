namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.AttributeSets;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:element</c> (XSLT 2.0 section 11.2): an element with a computed name and namespace, and the content of the sequence
/// constructor.
/// </summary>
/// <remarks>
/// <c>inherit-namespaces="no"</c> keeps the element children of the new element from inheriting its namespace nodes (section 5.7.1).
/// Limitations: <c>type</c> and <c>validation</c> (#23) are the unsupported construct error. The attribute sets of <c>use-attribute-sets</c> (#34) run before the content, so the content can override them.
/// </remarks>
internal sealed class XsltElementInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "element");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var ok = ConstructionCompile.CheckUnsupported(context, element, "xsl:element", "validation", "type");
        _ = XsltElementReader.TryGetAttribute(element, "use-attribute-sets", out var used);
        ok &= XsltAttributeSetUse.TryCompile(context, used, out var sets, out var setsEnd);
        ok &= ConstructionCompile.TryReadSwitch(context, element, "inherit-namespaces", "xsl:element", out var inherit);
        ok &= NameTemplate.TryCompile(context, true, out var name);
        ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out var body, out var slotEnd);
        if (!ok)
        {
            return false;
        }

        executable = new XsltElementExecutable(
            name,
            body,
            XsltElementResolver.LocationOf(element, null),
            Math.Max(slotEnd, setsEnd),
            sets,
            inherit
        );
        return true;
    }
}
