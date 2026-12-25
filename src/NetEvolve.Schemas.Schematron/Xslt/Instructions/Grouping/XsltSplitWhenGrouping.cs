namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Grouping;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>split-when</c> (XSLT 4.0): the condition is evaluated for every item but the first, with that item, its position, and the size of
/// the population as the focus, and with <c>$group</c> (the items of the group under construction) and <c>$next</c> (the item). A true
/// effective boolean value starts a new group with the item. A group has no grouping key.
/// </summary>
internal sealed class XsltSplitWhenGrouping : XsltGrouping
{
    private readonly QueryExpression _condition;
    private readonly int _groupSlot;
    private readonly int _nextSlot;

    internal XsltSplitWhenGrouping(QueryExpression condition, int groupSlot, DocumentLocation location)
        : base(location)
    {
        ArgumentNullException.ThrowIfNull(condition);

        _condition = condition;
        _groupSlot = groupSlot;
        _nextSlot = groupSlot + 1;
    }

    /// <inheritdoc />
    internal override ReadOnlySpan<int> ReferencedSlots => _condition.ReferencedSlots;

    /// <inheritdoc />
    internal override int SlotEnd => _nextSlot + 1;

    /// <inheritdoc />
    internal override QueryStatus TryGroup(XsltFrame frame, ItemBuffer items, List<XsltGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(groups);

        if (frame.Run is not IXsltFunctionRun run)
        {
            return Fail(
                frame,
                SchematronDiagnosticCodes.EvaluationFailed,
                "The run of the binding cannot bind the variables of split-when."
            );
        }

        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                frame.CancellationToken.ThrowIfCancellationRequested();
                var item = items.Get(i);
                if (i > 0)
                {
                    run.SetValue(_groupSlot, Sequence(items, groups[groups.Count - 1].Members));
                    run.SetValue(_nextSlot, XdmSequence.Create(in item));
                }

                var split = false;
                if (
                    i > 0
                    && run.TryEvaluateBoolean(_condition, QueryFocus.ForItem(in item, i + 1, -1, items), out split)
                        == QueryStatus.Problem
                )
                {
                    return QueryStatus.Problem;
                }

                if (i == 0 || split)
                {
                    groups.Add(new XsltGroup());
                }

                groups[groups.Count - 1].Members.Add(i);
            }

            return QueryStatus.Ok;
        }
        finally
        {
            run.ClearValue(_groupSlot);
            run.ClearValue(_nextSlot);
        }
    }

    internal static XdmSequence Sequence(ItemBuffer items, List<int> members)
    {
        var array = new XdmItem[members.Count];
        for (var i = 0; i < array.Length; i++)
        {
            array[i] = items.Get(members[i]);
        }

        return XdmSequence.Create(array);
    }
}
