namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>
/// <c>xsl:switch</c> (XSLT 4.0): evaluates the selector once into a slot of its own, then runs the first <c>xsl:when</c> whose
/// comparison with the selector is true; no later test and no other branch is evaluated. When none is true, the
/// <c>xsl:otherwise</c> branch runs, or nothing when there is none.
/// </summary>
internal sealed class XsltSwitchExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly QueryExpression _selector;
    private readonly int _selectorSlot;
    private readonly XsltSwitchBranch[] _branches;
    private readonly XsltSwitchBranch? _otherwise;
    private readonly int[] _slots;

    internal XsltSwitchExecutable(
        QueryExpression selector,
        int selectorSlot,
        XsltSwitchBranch[] branches,
        XsltSwitchBranch? otherwise,
        int slotEnd
    )
    {
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentNullException.ThrowIfNull(branches);

        _selector = selector;
        _selectorSlot = selectorSlot;
        _branches = branches;
        _otherwise = otherwise;
        SlotEnd = slotEnd;
        var slots = new SlotSet().Add(selector);
        foreach (var branch in branches)
        {
            _ = slots.Add(branch.ReferencedSlots);
        }

        if (otherwise is not null)
        {
            _ = slots.Add(otherwise.ReferencedSlots);
        }

        // The selector slot is written here and read by the tests of the branches; it is not a slot of the caller.
        _slots = Array.FindAll(slots.ToArray(), slot => slot != selectorSlot);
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

        if (frame.Run.TryBindVariable(_selectorSlot, _selector, frame.Focus) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        for (var i = 0; i < _branches.Length; i++)
        {
            if (frame.Run.TryEvaluateBoolean(_branches[i].Test!, frame.Focus, out var value) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            if (value)
            {
                return _branches[i].Run(frame, sink);
            }
        }

        return _otherwise is null ? QueryStatus.Ok : _otherwise.Run(frame, sink);
    }
}

/// <summary>A branch of <c>xsl:switch</c>: the comparison of its <c>test</c> with the selector, and the result by <c>select</c> or by content.</summary>
internal sealed class XsltSwitchBranch
{
    private readonly QueryExpression? _select;
    private readonly XsltBodyExecutable? _body;

    internal XsltSwitchBranch(QueryExpression? test, QueryExpression? select, XsltBodyExecutable? body)
    {
        Test = test;
        _select = select;
        _body = body;
        var slots = new SlotSet().Add(test).Add(select);
        ReferencedSlots = (_body is null ? slots : slots.Add(_body)).ToArray();
    }

    /// <summary>Gets the comparison of the test with the selector; <see langword="null"/> for <c>xsl:otherwise</c>.</summary>
    internal QueryExpression? Test { get; }

    /// <summary>Gets the slots that the branch reads.</summary>
    internal int[] ReferencedSlots { get; }

    /// <summary>Runs the result of the branch into the sink.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="sink">The sink.</param>
    /// <returns>The status of the run.</returns>
    internal QueryStatus Run(XsltFrame frame, ISequenceSink sink) =>
        _select is not null ? frame.Run.TryEvaluate(_select, frame.Focus, sink)
        : _body is not null ? _body.TryExecute(frame, sink)
        : QueryStatus.Ok;
}
