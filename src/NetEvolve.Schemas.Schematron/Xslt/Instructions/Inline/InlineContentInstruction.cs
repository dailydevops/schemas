namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Inline;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The Schematron <c>emph</c>, <c>dir</c>, and <c>span</c> in a sequence constructor: the content runs into the sink and the element adds
/// nothing of its own, because the items of a property carry no formatting.
/// </summary>
internal sealed class InlineContentInstruction : IXsltInstruction
{
    internal InlineContentInstruction(string local) => Name = Registration.Qualified(local);

    /// <inheritdoc />
    public XPathQName Name { get; }

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        problem = default;
        executable = null!;
        if (!FlowCompile.TryCompileBody(context, context.Element.Node.FirstChild, out var body, out var slotEnd))
        {
            return false;
        }

        executable = new InlineContentExecutable(body, slotEnd);
        return true;
    }
}
