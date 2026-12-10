namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.ResultDocument;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:result-document</c> (XSLT 3.0 section 19.1) for <c>fn:transform</c>: the content becomes a secondary result document that the
/// runner delivers under the resolved <c>href</c>. The shared catalog does not know the element, because a validation run has no output.
/// </summary>
/// <remarks>
/// Limitation: <c>type</c> and <c>validation</c> are the unsupported construct error (#23); <c>format</c> and the other serialization
/// attributes are not applied. <c>method</c>, <c>indent</c>, <c>omit-xml-declaration</c>, and <c>item-separator</c> override the unnamed
/// <c>xsl:output</c> declarations for the delivery format <c>serialized</c>.
/// </remarks>
internal sealed class XsltResultDocumentInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "result-document");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var ok = ConstructionCompile.CheckUnsupported(context, element, "xsl:result-document", "validation", "type");
        ok &= FlowCompile.TryReadTemplate(context, element, "href", out var href, out var template);
        var serialization = new List<(string Name, string? Constant, AttributeValueTemplate? Template)>();
        foreach (var name in XsltResultDocumentExecutable.SerializationAttributes)
        {
            ok &= FlowCompile.TryReadTemplate(context, element, name, out var constant, out var attribute);
            if (constant is not null || attribute is not null)
            {
                serialization.Add((name, constant, attribute));
            }
        }

        ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out var body, out var slotEnd);
        if (!ok)
        {
            return false;
        }

        executable = new XsltResultDocumentExecutable(
            href,
            template,
            body,
            serialization,
            XsltElementResolver.LocationOf(element, null),
            slotEnd
        );
        return true;
    }
}
