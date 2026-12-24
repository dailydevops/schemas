namespace NetEvolve.Schemas.Schematron.Xslt.RecordTypes;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.ItemTypes;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:record</c> (XSLT 4.0 draft, section "The xsl:record instruction", qtspecs issues 322 and 2365): constructs a map as
/// <c>xsl:map</c> does, with the same <see langword="select"/>, <see langword="duplicates"/>, and sequence constructor, and coerces it to
/// the labeled record type that <see langword="name"/> names. The coercion labels the map, applies the initial values of the fields that
/// the map leaves out, and checks the integrity constraint.
/// </summary>
/// <remarks>
/// Under any binding other than <c>xslt4</c> the element stays unsupported. Limitation: only labeled record types that a stylesheet declares
/// with <c>xsl:record-type</c> are found; the built-in named record types of the function library are not.
/// </remarks>
internal sealed class XsltRecordInstruction : IXsltXslt4Instruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "record");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        if (!string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal))
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.XsltUnsupported,
                "The XSLT element 'xsl:record' is not supported.",
                XsltElementResolver.LocationOf(element, null)
            );
            return false;
        }

        if (!XsltElementReader.TryGetAttribute(element, "name", out var nameText))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ElementMisplaced,
                "The xsl:record element has no name attribute.",
                element,
                "XTSE0010"
            );
            return false;
        }

        if (!XsltItemTypeInstruction.TryExpandName(element, nameText, out var name, out var failure, "xsl:record"))
        {
            XsltProblems.Report(context.Problems, failure.Code, failure.Message, element, failure.Constraint);
            return false;
        }

        if (XsltItemTypeTable.Of(element) is not { } table || !table.TryGet(name, out _))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ExpressionInvalid,
                $"The name '{nameText}' of xsl:record is not a labeled record type that the stylesheet declares.",
                element,
                null
            );
            return false;
        }

        if (
            !XsltSequenceType.TryParse(
                nameText.Trim(),
                XsltRecordExpression.StaticsOf(element),
                out var type,
                out var diagnostic
            )
        )
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ExpressionInvalid,
                $"The record type '{nameText}' of xsl:record is not valid: {diagnostic.Message}",
                element,
                diagnostic.Code
            );
            return false;
        }

        return XsltMapInstruction.TryCompileMap(context, true, "xsl:record", type, out executable);
    }
}
