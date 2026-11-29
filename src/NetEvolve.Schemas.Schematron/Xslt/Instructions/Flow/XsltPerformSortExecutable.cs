namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

/// <summary>
/// <c>xsl:perform-sort</c>: collects its input (the <see langword="select"/> expression, or the result of the sequence constructor)
/// into a bounded buffer, orders it with the shared <see cref="XsltSorter"/>, and pushes the items in that order. The focus is not
/// changed by the instruction; the keys are evaluated with each item as the context item.
/// </summary>
internal sealed class XsltPerformSortExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly QueryExpression? _select;
    private readonly XsltSortKey[] _keys;
    private readonly XsltBodyExecutable? _body;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltPerformSortExecutable(
        QueryExpression? select,
        XsltSortKey[] keys,
        XsltBodyExecutable? body,
        int slotEnd,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(keys);

        _select = select;
        _keys = keys;
        _body = body;
        _location = location;
        SlotEnd = XsltSortKey.MaxSlotEnd(keys, slotEnd);
        var slots = new SlotSet();
        if (select is not null)
        {
            _ = slots.Add(select);
        }

        if (body is not null)
        {
            _ = slots.Add(body);
        }

        foreach (var key in keys)
        {
            _ = slots.Add(key);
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

        using var items = new ItemBuffer(frame.MaxSequenceLength);
        if (_select is not null)
        {
            if (frame.Run.TryEvaluate(_select, frame.Focus, items) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }
        else if (TryRunBody(frame, sink, items) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (items.Overflow)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The input of xsl:perform-sort has more than the limit of {frame.MaxSequenceLength} items.",
                    _location
                )
            );
        }

        if (XsltSorter.TrySort(frame, _keys, items, out var order) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        for (var i = 0; i < order.Length; i++)
        {
            frame.CancellationToken.ThrowIfCancellationRequested();
            var item = items.Get(order[i]);
            sink.Item(in item);
        }

        return ConstructionOutput.Surface(frame, sink, _location);
    }

    // The constructor can build nodes, so it runs into an item sink on the name table of a temporary tree of the output sink.
    // Unlike a variable value, the items are not stored in the run (they are pushed to the sink right away), so the run needs no
    // temporary tree hooks (IXsltFunctionRun); the output sink check in TryBeginTree is the only one that applies.
    private QueryStatus TryRunBody(XsltFrame frame, ISequenceSink sink, ItemBuffer items)
    {
        if (!ConstructionOutput.TryBeginTree(frame, sink, _location, out var probe))
        {
            return QueryStatus.Problem;
        }

        var constructed = new ItemSequenceSink(probe.Names);
        _ = sink.EndTree(probe);
        if (_body!.TryExecute(frame, constructed) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        var result = constructed.Result;
        for (var i = 0; i < result.Count; i++)
        {
            var item = result[i];
            items.Item(in item);
        }

        return QueryStatus.Ok;
    }
}
