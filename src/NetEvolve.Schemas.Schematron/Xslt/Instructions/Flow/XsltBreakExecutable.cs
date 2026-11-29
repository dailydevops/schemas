namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>
/// <c>xsl:break</c>: produces its value with the focus of the iteration and tells the loop of <see cref="XsltIterateExecutable"/>
/// to stop; the completion of the loop does not run.
/// </summary>
internal sealed class XsltBreakExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly QueryExpression? _select;
    private readonly XsltBodyExecutable? _body;
    private readonly int[] _slots;

    internal XsltBreakExecutable(QueryExpression? select, XsltBodyExecutable? body, int slotEnd)
    {
        _select = select;
        _body = body;
        SlotEnd = slotEnd;
        _slots = new SlotSet().Add(select).Add(body).ToArray();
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

        var status = _select is null
            ? _body!.TryExecute(frame, sink)
            : frame.Run.TryEvaluate(_select, frame.Focus, sink);
        if (status == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (frame.Iteration is { } iteration)
        {
            iteration.Broke = true;
        }

        return QueryStatus.Ok;
    }
}
