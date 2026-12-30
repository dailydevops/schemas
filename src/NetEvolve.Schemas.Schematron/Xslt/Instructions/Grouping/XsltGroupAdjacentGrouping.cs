namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Grouping;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>group-adjacent</c>: the expression is evaluated for every item with the item as the focus and must give exactly one atomic value
/// (XTTE1100); an item starts a new group when its key differs from the key of the item before it, and joins that group otherwise.
/// With <c>composite="yes"</c> (XSLT 3.0) the key is the whole sequence of atomic values, of any length, compared item by item.
/// </summary>
internal sealed class XsltGroupAdjacentGrouping : XsltGrouping
{
    private readonly QueryExpression _key;
    private readonly bool _composite;

    internal XsltGroupAdjacentGrouping(
        QueryExpression key,
        DocumentLocation location,
        bool composite = false,
        bool atomicEqual = false
    )
        : base(location, atomicEqual)
    {
        ArgumentNullException.ThrowIfNull(key);

        _key = key;
        _composite = composite;
    }

    /// <inheritdoc />
    internal override ReadOnlySpan<int> ReferencedSlots => _key.ReferencedSlots;

    /// <inheritdoc />
    internal override bool IsIncremental => true;

    /// <inheritdoc />
    internal override int KeyCapacity(XsltFrame frame) => _composite ? frame.MaxSequenceLength : 2;

    /// <inheritdoc />
    internal override QueryStatus TryGroup(XsltFrame frame, ItemBuffer items, List<XsltGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(groups);

        using var cursor = new XsltGroupCursor(KeyCapacity(frame));
        for (var i = 0; i < items.Count; i++)
        {
            frame.CancellationToken.ThrowIfCancellationRequested();
            var item = items.Get(i);
            if (TryBegin(frame, cursor, in item, i + 1, items, out var started) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            if (started is not null)
            {
                groups.Add(started);
            }

            groups[groups.Count - 1].Members.Add(i);
        }

        return QueryStatus.Ok;
    }

    /// <inheritdoc />
    internal override QueryStatus TryBegin(
        XsltFrame frame,
        XsltGroupCursor cursor,
        in XdmItem item,
        int position,
        IFocusSizeSource? focus,
        out XsltGroup? group
    )
    {
        group = null;
        // Two values are enough to tell that the key is not one value: a second one is dropped and flagged, and counts as two as well.
        var keys = cursor.Keys;
        keys.Reset();
        if (frame.Run.TryEvaluate(_key, QueryFocus.ForItem(in item, position, -1, focus), keys) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (_composite && keys.Overflow)
        {
            return Fail(
                frame,
                SchematronDiagnosticCodes.EvaluationLimitStop,
                $"The group-adjacent expression has more than the limit of {frame.MaxSequenceLength} keys for an item."
            );
        }

        if (!_composite && keys.Count != 1)
        {
            return Fail(
                frame,
                SchematronDiagnosticCodes.EvaluationFailed,
                "The group-adjacent expression gave no value or more than one value for an item (XTTE1100).",
                "XTTE1100"
            );
        }

        XsltGroup created;
        string text;
        if (_composite)
        {
            if (TryCompositeKey(frame, keys, out var sequence, out text) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            created = new XsltGroup(sequence);
        }
        else
        {
            if (TryKey(frame, keys.Get(0), out var atom, out text) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            created = new XsltGroup(in atom);
        }

        if (cursor.PreviousKey is null || !string.Equals(cursor.PreviousKey, text, StringComparison.Ordinal))
        {
            group = created;
        }

        cursor.PreviousKey = text;
        cursor.Count++;
        return QueryStatus.Ok;
    }
}
