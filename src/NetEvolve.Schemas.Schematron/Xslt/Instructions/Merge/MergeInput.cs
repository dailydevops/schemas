namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Merge;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// One merge input of <c>xsl:merge</c>: the items of one evaluation of <see langword="select"/>, the classified merge key values of every item
/// (row-major, one per key), and the key values as the atomic items that <c>current-merge-key</c> returns. The order of the keys
/// (ascending or descending) is the one of the first merge source, which the compile checks to agree in every source.
/// </summary>
internal sealed class MergeInput(int source, int count, int width)
{
    /// <summary>Reads the next window of a streamed input: the items of the next burst that has any, or <see langword="null"/> at the end.</summary>
    /// <param name="next">The window.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when the read failed; the frame holds the problem.</returns>
    internal delegate QueryStatus WindowReader(out MergeInput? next);

    /// <summary>Gets or sets the reader of the next window of a streamed input, or <see langword="null"/> for an input that is whole.</summary>
    internal WindowReader? Reader { get; set; }

    /// <summary>Replaces the items and keys of this input by those of its next window.</summary>
    /// <param name="next">The window.</param>
    internal void Replace(MergeInput next)
    {
        ArgumentNullException.ThrowIfNull(next);

        Items = next.Items;
        Values = next.Values;
        Raw = next.Raw;
    }

    /// <summary>Copies one item with its keys into an input of its own, which stays valid when this input moves on to its next window.</summary>
    /// <param name="index">The index of the item.</param>
    internal MergeInput Snapshot(int index)
    {
        var copy = new MergeInput(Source, 1, width);
        copy.Items[0] = Items[index];
        for (var k = 0; k < width; k++)
        {
            copy.Values[k] = Values[(index * width) + k];
            copy.Raw[k] = Raw[(index * width) + k];
        }

        return copy;
    }

    /// <summary>Gets the index of the merge source this input belongs to.</summary>
    internal int Source { get; } = source;

    /// <summary>Gets the items.</summary>
    internal XdmItem[] Items { get; private set; } = new XdmItem[count];

    /// <summary>Gets the classified key values, <c>width</c> per item.</summary>
    internal SortValue[] Values { get; private set; } = new SortValue[count * width];

    /// <summary>Gets the key items as evaluated, <c>width</c> per item; the empty key has no items and a composite key (XSLT 4.0) several.</summary>
    internal XdmItem[][] Raw { get; private set; } = new XdmItem[count * width][];

    /// <summary>Compares the keys of two items, honoring the direction of every key.</summary>
    /// <param name="a">The input of the first item.</param>
    /// <param name="i">The index of the first item.</param>
    /// <param name="b">The input of the second item.</param>
    /// <param name="j">The index of the second item.</param>
    /// <param name="keys">The keys of the merge, for their direction.</param>
    /// <param name="comparable"><see langword="false"/> when two values cannot be compared.</param>
    /// <returns>A negative number, zero, or a positive number.</returns>
    internal static int Compare(MergeInput a, int i, MergeInput b, int j, XsltSortKey[] keys, out bool comparable)
    {
        var width = keys.Length;
        for (var k = 0; k < width; k++)
        {
            var order = XsltSorter.Compare(in a.Values[(i * width) + k], in b.Values[(j * width) + k], out comparable);
            if (!comparable)
            {
                return 0;
            }

            if (order != 0)
            {
                return keys[k].Descending ? -order : order;
            }
        }

        comparable = true;
        return 0;
    }

    /// <summary>Checks that no item is after an item with a smaller key.</summary>
    /// <param name="keys">The keys of the merge.</param>
    /// <param name="unsorted"><see langword="true"/> when the input is not in key order; <see langword="false"/> when two values cannot be compared.</param>
    /// <returns><see langword="true"/> when the input is in key order.</returns>
    internal bool TryCheckOrder(XsltSortKey[] keys, out bool unsorted)
    {
        unsorted = false;
        for (var i = 1; i < Items.Length; i++)
        {
            var order = Compare(this, i - 1, this, i, keys, out var comparable);
            if (!comparable)
            {
                return false;
            }

            if (order > 0)
            {
                unsorted = true;
                return false;
            }
        }

        return true;
    }

    /// <summary>Sorts the input by its keys; the sort is stable.</summary>
    /// <param name="keys">The keys of the merge.</param>
    /// <returns><see langword="false"/> when two values cannot be compared.</returns>
    internal bool TrySort(XsltSortKey[] keys)
    {
        var width = keys.Length;
        var order = new int[Items.Length];
        for (var i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }

        var comparableAll = true;
        // The index is the last tiebreaker, so equal items keep their order although Array.Sort is not stable.
        Array.Sort(order, (x, y) =>
        {
            var result = Compare(this, x, this, y, keys, out var comparable);
            comparableAll &= comparable;
            return result != 0 ? result : x.CompareTo(y);
        });
        if (!comparableAll)
        {
            return false;
        }

        var items = new XdmItem[Items.Length];
        var values = new SortValue[Values.Length];
        var raw = new XdmItem[Raw.Length][];
        for (var n = 0; n < order.Length; n++)
        {
            items[n] = Items[order[n]];
            for (var k = 0; k < width; k++)
            {
                values[(n * width) + k] = Values[(order[n] * width) + k];
                raw[(n * width) + k] = Raw[(order[n] * width) + k];
            }
        }

        Items = items;
        Values = values;
        Raw = raw;
        return true;
    }

    /// <summary>Gets the merge key of an item as atomic values: a node becomes its string value as untyped atomic, an empty key is left out.</summary>
    /// <param name="index">The index of the item.</param>
    /// <returns>The key sequence.</returns>
    internal XdmSequence KeyOf(int index)
    {
        var width = Raw.Length / Math.Max(Items.Length, 1);
        var key = new List<XdmItem>(width);
        for (var k = 0; k < width; k++)
        {
            foreach (var item in Raw[(index * width) + k])
            {
                key.Add(item.TryGetNode(out var node) ? XdmItem.FromUntypedAtomic(node.StringValue()) : item);
            }
        }

        return XdmSequence.Create(key.ToArray());
    }
}
