namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Grouping;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>merge-when</c> (XSLT 4.0): every item starts as a group of its own, keyed by its position. The groups are compared pairwise in
/// the order (1,2), (1,3) ... (1,n), (2,3) ... with <c>$group-a</c> and <c>$group-b</c>; the focus is absent (see the remarks), the position of the
/// first group, and the number of groups. A true effective boolean value merges the second group into the first, in population order
/// with the keys in ascending order, and the comparison starts again. It ends when no pair merges or one group is left. The grouping
/// key of a group is the sequence of the positions of its items.
/// </summary>
/// <remarks>
/// Limitation: the seam of the binding (<see cref="QueryFocus"/>) cannot carry a context position or size without a context item, so the
/// focus is absent altogether and <c>position()</c> and <c>last()</c> in the condition are the dynamic error XPDY0002.
/// </remarks>
internal sealed class XsltMergeWhenGrouping : XsltGrouping
{
    private readonly QueryExpression _condition;
    private readonly int _firstSlot;
    private readonly int _secondSlot;

    internal XsltMergeWhenGrouping(QueryExpression condition, int firstSlot, DocumentLocation location)
        : base(location)
    {
        ArgumentNullException.ThrowIfNull(condition);

        _condition = condition;
        _firstSlot = firstSlot;
        _secondSlot = firstSlot + 1;
    }

    /// <inheritdoc />
    internal override ReadOnlySpan<int> ReferencedSlots => _condition.ReferencedSlots;

    /// <inheritdoc />
    internal override int SlotEnd => _secondSlot + 1;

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
                "The run of the binding cannot bind the variables of merge-when."
            );
        }

        var clusters = new List<List<int>>(items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            clusters.Add([i]);
        }

        try
        {
            var merged = true;
            while (merged && clusters.Count > 1)
            {
                merged = false;
                for (var a = 0; a < clusters.Count - 1 && !merged; a++)
                {
                    run.SetValue(_firstSlot, XsltSplitWhenGrouping.Sequence(items, clusters[a]));
                    for (var b = a + 1; b < clusters.Count; b++)
                    {
                        frame.CancellationToken.ThrowIfCancellationRequested();
                        run.SetValue(_secondSlot, XsltSplitWhenGrouping.Sequence(items, clusters[b]));
                        if (
                            run.TryEvaluateBoolean(_condition, default(QueryFocus), out var join) == QueryStatus.Problem
                        )
                        {
                            return QueryStatus.Problem;
                        }

                        if (join)
                        {
                            clusters[a] = Merge(clusters[a], clusters[b]);
                            clusters.RemoveAt(b);
                            merged = true;
                            break;
                        }
                    }
                }
            }
        }
        finally
        {
            run.ClearValue(_firstSlot);
            run.ClearValue(_secondSlot);
        }

        foreach (var cluster in clusters)
        {
            var keys = new XdmItem[cluster.Count];
            for (var i = 0; i < keys.Length; i++)
            {
                keys[i] = XdmItem.FromInteger(cluster[i] + 1L);
            }

            var group = new XsltGroup(XdmSequence.Create(keys));
            group.Members.AddRange(cluster);
            groups.Add(group);
        }

        return QueryStatus.Ok;
    }

    // Two ascending lists of positions into one ascending list.
    private static List<int> Merge(List<int> first, List<int> second)
    {
        var result = new List<int>(first.Count + second.Count);
        int x = 0,
            y = 0;
        while (x < first.Count || y < second.Count)
        {
            result.Add(y >= second.Count || (x < first.Count && first[x] < second[y]) ? first[x++] : second[y++]);
        }

        return result;
    }
}
