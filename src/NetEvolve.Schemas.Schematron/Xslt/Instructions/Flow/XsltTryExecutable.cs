namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>
/// <c>xsl:try</c> (XSLT 3.0 section 8.3): runs the body, or the <see langword="select"/>, and when it fails with a dynamic error that a
/// clause accepts, drops the output of the body and runs that <c>xsl:catch</c>. With rollback the output of the body reaches the sink
/// only after the body has completed; without it the body writes straight into the sink and a caught error leaves what was written.
/// A limit violation, a denied resource, and a cancellation are not caught, and an error that no clause accepts stays the error.
/// </summary>
internal sealed class XsltTryExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly QueryExpression? _select;
    private readonly XsltBodyExecutable? _body;
    private readonly XsltCatchClause[] _catches;
    private readonly bool _rollback;
    private readonly int[] _slots;

    internal XsltTryExecutable(
        QueryExpression? select,
        XsltBodyExecutable? body,
        XsltCatchClause[] catches,
        bool rollback,
        int slotEnd
    )
    {
        ArgumentNullException.ThrowIfNull(catches);

        _select = select;
        _body = body;
        _catches = catches;
        _rollback = rollback;
        SlotEnd = slotEnd;
        var slots = new SlotSet().Add(select).Add(body);
        foreach (var clause in catches)
        {
            clause.AddSlots(slots);
        }

        _slots = slots.ToArray();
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

        if (frame.Run is IXsltFunctionRun { FunctionCalls: XsltFunctionHost host })
        {
            host.Caller.CallDepth.ClearFailure();
        }

        var recording = _rollback ? new RecordingSink(sink) : null;
        var status = RunBody(frame, recording ?? sink);
        if (status == QueryStatus.Ok)
        {
            recording?.Replay();
            return QueryStatus.Ok;
        }

        var problem = frame.TakeProblem();
        if (XsltCatchClause.IsCatchable(in problem))
        {
            foreach (var clause in _catches)
            {
                if (clause.Matches(in problem))
                {
                    return clause.Run(frame, in problem, sink);
                }
            }
        }

        return frame.Fail(in problem);
    }

    private QueryStatus RunBody(XsltFrame frame, ISequenceSink sink) =>
        _select is null ? _body!.TryExecute(frame, sink) : frame.Run.TryEvaluate(_select, frame.Focus, sink);
}
