namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:otherwise</c> (XSLT 2.0 section 8.2): the last branch of <c>xsl:choose</c>, a sequence constructor, or under <c>xslt4</c> a <see langword="select"/>,
/// that runs when no <c>xsl:when</c> test is true. It is a structural child, registered for <see cref="XsltPosition.Child"/>; <c>xsl:choose</c>
/// reads it directly.
/// </summary>
internal sealed class XsltOtherwiseInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "otherwise");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Child;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        problem = default;
        var ok = TryRead(context, context.Element, out var body, out _);
        executable = ok ? body : null!;
        return ok;
    }

    /// <summary>Reads an <c>xsl:otherwise</c> element.</summary>
    /// <param name="context">The compile context; its scope is the scope the element sits in.</param>
    /// <param name="element">The element.</param>
    /// <param name="body">The compiled body or select when the result is <see langword="true"/>.</param>
    /// <param name="slotEnd">The first slot above every slot of the body.</param>
    /// <returns><see langword="true"/> when the body compiled.</returns>
    internal static bool TryRead(
        XsltCompileContext context,
        XPathNode element,
        out XsltExecutable body,
        out int slotEnd
    )
    {
        ArgumentNullException.ThrowIfNull(context);

        context = context.InRoleOf(element);

        QueryExpression? select = null;
        var ok =
            !string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal)
            || FlowCompile.TryReadValue(context, element, "xsl:otherwise", "select", "XTSE3185", out select);
        ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out var content, out slotEnd);
        body = select is null ? content : new XsltSequenceExecutable(select);
        return ok;
    }
}
