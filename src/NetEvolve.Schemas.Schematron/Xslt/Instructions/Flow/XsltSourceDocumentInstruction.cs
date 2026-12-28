namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.ImportSchema;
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
/// <c>use-accumulators</c> and <c>type</c> are the unsupported construct error, and <c>validation</c> together with <c>type</c> is
/// XTSE1505. <c>validation</c> with <c>preserve</c> or <c>strip</c> has no effect on a freshly loaded document; <c>strict</c> and
/// <c>lax</c> need <c>xslt4</c> and exactly one <c>xsl:import-schema</c> without a <c>role</c>, and an invalid document is XTTE1510 or
/// XTTE1515 (XTTE1512 is not told apart). Under <c>xslt4</c> the six load
/// options (<see cref="XsltLoadOptions"/>) are the option map of <c>document()</c> (#2903, #2986); under <c>xslt3</c> they are ignored.
/// <c>stable</c> of <c>xslt4</c> is validated and has no further effect, because <c>document()</c> returns the same node for the same URI
/// and option set; under <c>xslt3</c> it is ignored.
/// </remarks>
internal sealed class XsltSourceDocumentInstruction : IXsltInstruction
{
    private static readonly string[] YesNo = ["yes", "no", "true", "false", "1", "0"];

    private static readonly string[] Validations = ["strict", "lax", "preserve", "strip"];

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

        if (
            XsltElementReader.TryGetAttribute(element, "validation", out _)
            && XsltElementReader.TryGetAttribute(element, "type", out _)
        )
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                "The xsl:source-document element has both a validation and a type attribute (XTSE1505).",
                element,
                "XTSE1505"
            );
            return false;
        }

        foreach (var name in new[] { "use-accumulators", "type" })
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
        if (
            !FlowCompile.TryReadChoice(
                context,
                element,
                "validation",
                "xsl:source-document",
                Validations,
                out var validation
            )
        )
        {
            return false;
        }

        string? invalidCode = null;
        if (validation is "strict" or "lax")
        {
            if (!QueryBindingNames.IsXslt4(binding.Name) || XsltSchemaImports.ValidatorOf(element) is null)
            {
                return Unsupported(
                    context,
                    $"validation=\"{validation}\" of xsl:source-document needs the xslt4 query binding and exactly one xsl:import-schema without a role whose importer can validate."
                );
            }

            invalidCode = validation is "strict" ? "XTTE1510" : "XTTE1515";
            var entry = $"'xsd-validation': '{validation}'";
            options = options is null ? $"map{{{entry}}}" : $"{options.Substring(0, options.Length - 1)}, {entry}}}";
        }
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
            XsltElementResolver.LocationOf(element, null),
            invalidCode
        );
        return true;
    }

    private static bool Unsupported(XsltCompileContext context, string message)
    {
        XsltProblems.Report(context.Problems, SchematronDiagnosticCodes.XsltUnsupported, message, context.Element);
        return false;
    }
}
