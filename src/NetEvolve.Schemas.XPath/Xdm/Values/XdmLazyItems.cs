namespace NetEvolve.Schemas.XPath.Xdm.Values;

using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.XPath.Evaluation.Paths;

/// <summary>Holds the source of a lazy sequence: it is enumerated once, on the first read, and the result is kept.</summary>
/// <remarks>
/// Reading <see cref="Items"/> is safe from several threads: concurrent first reads may each enumerate the source, one result is published with
/// <see cref="Interlocked.CompareExchange{T}(ref T, T, T)"/> and every reader sees that one array; the source is not cleared, so a reader that is still draining always has it.
/// The first read drains the whole source. The one
/// exception is <see cref="UnreadSource"/>: <c>fn:count</c>, <c>fn:exists</c>, <c>fn:empty</c>, <c>fn:subsequence</c>, <c>fn:zero-or-one</c>, <c>fn:one-or-more</c>, <c>fn:exactly-one</c>,
/// <c>fn:head</c>, <c>fn:take-while</c>, and a filter expression with a positional predicate pull from a source that nobody has read without keeping the items (<see cref="XdmSequenceCursor"/>),
/// so a source can be enumerated more than once. The lookup operator <c>?</c>, the simple map operator <c>!</c> (when its right side reads the focus only), <c>fn:index-of</c>, <c>fn:index-where</c>, and an
/// open-ended <c>fn:slice</c> return a lazy sequence of their own over such a source, so a chain of them reads from an unbounded source only as far as the last consumer needs (#3390).
/// </remarks>
internal sealed class XdmLazyItems
{
    private readonly IEnumerable<XdmItem>? _source;
    private XdmItem[]? _items;

    internal XdmLazyItems(IEnumerable<XdmItem> source) => _source = source;

    internal XdmItem[] Items => _items ?? Drain();

    /// <summary>Gets the source while nobody has read the sequence; <see langword="null"/> afterwards, when <see cref="Items"/> holds the items.</summary>
    internal IEnumerable<XdmItem>? UnreadSource => _items is null ? _source : null;

    private XdmItem[] Drain()
    {
        var list = default(XdmItemList);
        XdmItem[] drained;
        try
        {
            foreach (var item in _source!)
            {
                list.Add(item);
            }

            drained = list.Items.ToArray();
        }
        finally
        {
            list.Dispose();
        }

        return Interlocked.CompareExchange(ref _items, drained, null) ?? drained;
    }
}
