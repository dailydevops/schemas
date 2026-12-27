namespace NetEvolve.Schemas.XPath.Evaluation.Ordering;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Identity and document order of generic nodes, which are XNodes and JNodes (Data Model 4.0, "Document order"): two XNodes and two
/// JNodes follow the rules of their model; across the two models the order is stable but implementation-dependent, here every XNode
/// before every JNode. The list is sorted and deduplicated by these rules.
/// </summary>
internal static class GNodeOrder
{
    /// <summary>Determines whether a span has a JNode.</summary>
    /// <param name="items">The items.</param>
    /// <returns><see langword="true"/> when at least one item is a JNode.</returns>
    public static bool HasJNode(ReadOnlySpan<XdmItem> items)
    {
        for (var i = 0; i < items.Length; i++)
        {
            if (items[i].IsJNode)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Compares two generic nodes in document order.</summary>
    /// <param name="left">The first node; an XNode or a JNode.</param>
    /// <param name="right">The second node; an XNode or a JNode.</param>
    /// <returns>Less than zero when <paramref name="left"/> comes first, zero for the same node, greater than zero otherwise.</returns>
    public static int Compare(in XdmItem left, in XdmItem right)
    {
        if (left.TryGetNode(out var leftNode))
        {
            return right.TryGetNode(out var rightNode) ? leftNode.CompareDocumentOrder(rightNode) : -1;
        }

        if (!left.TryGetJNode(out var leftJNode))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        return right.TryGetJNode(out var rightJNode) ? leftJNode.CompareDocumentOrder(rightJNode)
            : right.IsNode ? 1
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    /// <summary>Determines whether two generic nodes are the same node.</summary>
    /// <param name="left">The first node.</param>
    /// <param name="right">The second node.</param>
    /// <returns><see langword="true"/> when both are the same node.</returns>
    public static bool IsSame(in XdmItem left, in XdmItem right) => Compare(in left, in right) == 0;

    /// <summary>Sorts a list of generic nodes into document order and removes the duplicates.</summary>
    /// <param name="items">The nodes.</param>
    /// <returns>The nodes in document order without duplicates.</returns>
    public static List<XdmItem> SortDistinct(ReadOnlySpan<XdmItem> items)
    {
        var sorted = new List<XdmItem>(items.Length);
        for (var i = 0; i < items.Length; i++)
        {
            sorted.Add(items[i]);
        }

        // List.Sort is not stable, but equal nodes are the same node, so which one stays does not matter.
        sorted.Sort(static (a, b) => Compare(in a, in b));
        var write = 0;
        for (var read = 0; read < sorted.Count; read++)
        {
            if (write == 0 || Compare(sorted[write - 1], sorted[read]) != 0)
            {
                sorted[write++] = sorted[read];
            }
        }

        sorted.RemoveRange(write, sorted.Count - write);
        return sorted;
    }
}
