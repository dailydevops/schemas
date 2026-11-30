namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary><c>xsl:where-populated</c> (XSLT 3.0 section 8.4.1): a sequence constructor whose deemed-empty items are dropped.</summary>
internal sealed class XsltWherePopulatedInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "where-populated");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        problem = default;
        var ok = FlowCompile.TryCompileBody(context, context.Element.Node.FirstChild, out var body, out var slotEnd);
        executable = ok
            ? new XsltWherePopulatedExecutable(body, slotEnd, XsltElementResolver.LocationOf(context.Element, null))
            : null!;
        return ok;
    }
}
