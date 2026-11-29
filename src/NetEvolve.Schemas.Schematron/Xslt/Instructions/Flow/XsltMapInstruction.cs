namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:map</c> (XSLT 3.0 section 22.1.1): the sequence constructor yields maps, and the result is one map with all their entries.
/// </summary>
/// <remarks>Limitation: the <see langword="on-duplicates"/> attribute is not supported; a duplicate key is always the dynamic error XTDE3365.</remarks>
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
        if (XsltElementReader.TryGetAttribute(context.Element, "on-duplicates", out _))
        {
            FlowCompile.Report(
                context,
                SchematronDiagnosticCodes.XsltUnsupported,
                "The on-duplicates attribute of xsl:map is not supported (limitation).",
                context.Element,
                null
            );
            return false;
        }

        if (!FlowCompile.TryCompileBody(context, context.Element.Node.FirstChild, out var body, out var slotEnd))
        {
            return false;
        }

        executable = new XsltMapExecutable(body, slotEnd, XsltElementResolver.LocationOf(context.Element, null));
        return true;
    }
}
