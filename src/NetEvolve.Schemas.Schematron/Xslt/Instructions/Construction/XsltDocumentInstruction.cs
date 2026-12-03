namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:document</c> (XSLT 2.0 section 11.5): a document node whose children are the content of the sequence constructor.
/// </summary>
/// <remarks>
/// Limitation: <c>type</c> and <c>validation</c> are the unsupported construct error (#23). Under the binding <c>xslt1.1</c> the element
/// is the multiple output form of the XSLT 1.1 working draft (section 16.5) when it has <c>href</c>, which is the unsupported construct error too.
/// </remarks>
internal sealed class XsltDocumentInstruction : IXsltInstruction
{
    private const string HrefReason =
        "XSLT 1.1 section 16.5 writes a further output document, and a validator has no output";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "document");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var ok = ConstructionCompile.CheckUnsupported(context, element, "xsl:document", "validation", "type");
        if (
            string.Equals(context.Binding?.Name, "xslt1.1", StringComparison.Ordinal)
            && XsltElementReader.TryGetAttribute(element, "href", out _)
        )
        {
            // XSLT 1.1 working draft, section 16.5: xsl:document with href writes a further output document.
            ConstructionCompile.ReportUnsupported(context, element, "href", "xsl:document", HrefReason);
            ok = false;
        }

        ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out var body, out var slotEnd);
        if (!ok)
        {
            return false;
        }

        executable = new XsltDocumentExecutable(body, XsltElementResolver.LocationOf(element, null), slotEnd);
        return true;
    }
}
