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
