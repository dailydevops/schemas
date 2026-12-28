namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:source-document</c> (XSLT 3.0 section 18.1): a required <c>href</c> attribute value template and a sequence constructor that
/// runs with the document the reference names as the context item. This is the non-streaming slice (#31): the document is loaded as a
/// tree by <c>document()</c>, so it goes through the resolver and the document pool like <c>doc()</c>, and the instruction runs as an
/// <c>xsl:for-each</c> over that one node. The instruction is an XSLT 3.0 feature, so any other binding gets the unsupported construct
/// error.
/// </summary>
/// <remarks>
/// Limitations: <c>streamable</c> is read and ignored, because the package has no streaming engine and no streamability analysis (#31);
/// <c>use-accumulators</c>, <c>validation</c>, and <c>type</c> are the unsupported construct error. Under <c>xslt4</c> the six load
/// options (<see cref="XsltLoadOptions"/>) are the option map of <c>document()</c> (#2903, #2986); under <c>xslt3</c> they are ignored.
/// <c>stable</c> of <c>xslt4</c> is validated and has no further effect, because <c>document()</c> returns the same node for the same URI
/// and option set; under <c>xslt3</c> it is ignored.
/// </remarks>
internal sealed class XsltSourceDocumentInstruction : IXsltInstruction
{
    private static readonly string[] YesNo = ["yes", "no", "true", "false", "1", "0"];

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "source-document");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var binding = context.Binding
            ?? throw new InvalidOperationException(
                "The compiler of the context gave no query binding for an expression."
            );
        if (!QueryBindingNames.IsXslt3OrLater(binding.Name))
        {
            return Unsupported(
                context,
                "The xsl:source-document instruction is an XSLT 3.0 feature and needs the xslt3 query binding."
            );
        }

        foreach (var name in new[] { "use-accumulators", "validation", "type" })
        {
            if (XsltElementReader.TryGetAttribute(element, name, out _))
            {
                return Unsupported(context, $"The {name} attribute of xsl:source-document is not supported (#31).");
            }
        }

        var ok = FlowCompile.TryReadChoice(context, element, "streamable", "xsl:source-document", YesNo, out _);
        // stable needs no work beyond validation: document() pools per URI and option set, so every load is already stable.
        if (QueryBindingNames.IsXslt4(binding.Name))
        {
            ok &= FlowCompile.TryReadChoice(
                context,
                element,
                "stable",
                "xsl:source-document",
                FlowCompile.Booleans,
                out _
            );
        }

        ok &= XsltLoadOptions.TryRead(context, element, "xsl:source-document", out var options);
        QueryExpression? select = null;
        if (XsltElementReader.TryGetAttribute(element, "href", out var href))
        {
            ok &=
                AttributeValueTemplate.TryToXPath(context, element, "href", href, out var xpath)
                && FlowCompile.TryCompileExpression(
                    context,
                    options is null ? $"document({xpath})" : $"document({xpath}, {options})",
                    QueryExpressionKind.Value,
                    out select
                );
        }
        else
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:source-document element has no href attribute.",
                element
            );
            ok = false;
        }

        ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out var body, out var slotEnd);
        if (!ok)
        {
            return false;
        }

        executable = new XsltForEachExecutable(
            select!,
            [],
            body,
            slotEnd,
            null,
            null,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }

    private static bool Unsupported(XsltCompileContext context, string message)
    {
        XsltProblems.Report(context.Problems, SchematronDiagnosticCodes.XsltUnsupported, message, context.Element);
        return false;
    }
}
