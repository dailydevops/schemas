namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

/// <summary>
/// A compiled <c>xsl:apply-templates</c> (XSLT 2.0 section 6.4): it evaluates <see langword="select"/> in the focus of the caller into a
/// bounded buffer and hands the items to the template caller of the run, which chooses a template per node and runs it into the same sink.
/// </summary>
internal sealed class XsltApplyTemplatesExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly QueryExpression _select;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltApplyTemplatesExecutable(QueryExpression select, int slotEnd, DocumentLocation location)
    {
        ArgumentNullException.ThrowIfNull(select);

        _select = select;
        SlotEnd = slotEnd;
        _location = location;
        _slots = new SlotSet().Add(select).ToArray();
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    public int SlotEnd { get; }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        if (
            frame.Run is not IXsltFunctionRun run
            || run.FunctionCalls is not XsltFunctionHost { Templates: { } caller }
        )
        {
            return ConstructionOutput.Unsupported(frame, _location, "The run cannot apply templates.");
        }

        using var items = new ItemBuffer(frame.MaxSequenceLength);
        if (frame.Run.TryEvaluate(_select, frame.Focus, items) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (items.Overflow)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The select of xsl:apply-templates has more than the limit of {frame.MaxSequenceLength} items.",
                    _location
                )
            );
        }

        return caller.TryApply(frame, sink, items, _location);
    }
}
