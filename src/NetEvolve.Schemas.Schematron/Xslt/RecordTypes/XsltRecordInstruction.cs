namespace NetEvolve.Schemas.Schematron.Xslt.RecordTypes;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.ItemTypes;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// <c>xsl:record</c> (XSLT 4.0 draft, section "The xsl:record instruction", qtspecs issues 322 and 2365): constructs a map as
/// <c>xsl:map</c> does, with the same <see langword="select"/>, <see langword="duplicates"/>, and sequence constructor, and coerces it to
/// the labeled record type that <see langword="name"/> names. The coercion labels the map, applies the initial values of the fields that
/// the map leaves out, and checks the integrity constraint.
/// </summary>
/// <remarks>
/// Under any binding other than <c>xslt4</c> the element stays unsupported: the registry resolves it as unregistered there
/// (<see cref="IXsltXslt4Instruction"/>). The name is that of a record type which the stylesheet declares with <c>xsl:record-type</c>, or of a
/// built-in record type of the function library.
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

        if (XsltItemTypeTable.Of(element)?.TryGet(name, out _) != true && !BuiltInRecordTypes.TryGet(name, out _))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ExpressionInvalid,
                $"The name '{nameText}' of xsl:record is not a labeled record type that the stylesheet declares or that is built in.",
                element,
                null
            );
            return false;
        }

        // The name is that of a record type, so it is a valid sequence type; the parse cannot fail.
        return !XsltSequenceType.TryParse(
            nameText.Trim(),
            XsltRecordExpression.StaticsOf(element),
            out var type,
            out var diagnostic
        )
            ? throw new InvalidOperationException(
                $"The record type '{nameText}' is not a sequence type: {diagnostic.Message}"
            )
            : XsltMapInstruction.TryCompileMap(context, true, "xsl:record", type, out executable);
    }
}
