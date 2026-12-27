namespace NetEvolve.Schemas.XPath.Evaluation.Axes;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Walks an axis from a JNode (XPath 4.0, "Axes"): the nodes come from the tree of the origin, in document order for a forward axis and
/// in reverse document order, nearest first, for a reverse axis, which is the order that positions count in.
/// </summary>
/// <remarks>
/// <para>
/// A JNode that the <c>item</c> axis returned is not a child of its parent, so it is never reached by <c>child</c> or
/// <c>descendant</c> and it has no siblings; it does take part in <c>parent</c>, <c>ancestor</c>, <c>following</c>, and
/// <c>preceding</c>. The <c>following</c> axis of such a node includes the children of its parent (qt4cg/qtspecs issue 3068).
/// </para>
/// Limitations: the children are produced by a scan of the entries of the map or the members of the array, so a selector on a key
/// reads the whole level; the walks hold no state across origins.
/// </remarks>
internal static class JNodeAxisWalker
{
    /// <summary>Walks one axis.</summary>
    /// <param name="origin">The origin.</param>
    /// <param name="axis">The axis.</param>
    /// <returns>The nodes in the order of the axis.</returns>
    /// <exception cref="XPathException">The axis is <c>attribute</c> or <see langword="namespace"/>, which are defined for XNodes only (XPTY0004).</exception>
    public static IEnumerable<XdmJNode> Walk(XdmJNode origin, Axis axis)
    {
        ArgumentNullException.ThrowIfNull(origin);

        switch (axis)
        {
            case Axis.Attribute:
            case Axis.Namespace:
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            case Axis.Child:
                return origin.Children();
            case Axis.Item:
                return origin.ItemAxis();
            case Axis.Self:
                return [origin];
            case Axis.Parent:
                return origin.Parent is { } parent ? [parent] : [];
            case Axis.Descendant:
                return Descendants(origin, includeSelf: false);
            case Axis.DescendantOrSelf:
                return Descendants(origin, includeSelf: true);
            case Axis.Ancestor:
                return Ancestors(origin, includeSelf: false);
            case Axis.AncestorOrSelf:
                return Ancestors(origin, includeSelf: true);
            case Axis.FollowingSibling:
                return FollowingSiblings(origin, includeSelf: false);
            case Axis.FollowingSiblingOrSelf:
                return FollowingSiblings(origin, includeSelf: true);
            case Axis.PrecedingSibling:
                return PrecedingSiblings(origin, includeSelf: false);
            case Axis.PrecedingSiblingOrSelf:
                return PrecedingSiblings(origin, includeSelf: true);
            case Axis.Following:
                return Following(origin, includeSelf: false);
            case Axis.FollowingOrSelf:
                return Following(origin, includeSelf: true);
            case Axis.Preceding:
                return Preceding(origin, includeSelf: false);
            case Axis.PrecedingOrSelf:
                return Preceding(origin, includeSelf: true);
            default:
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }
    }

    /// <summary>Gets the root of the tree of a node.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The root.</returns>
    public static XdmJNode Root(XdmJNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        var root = node;
        while (root.Parent is { } parent)
        {
            root = parent;
        }

        return root;
    }

    private static IEnumerable<XdmJNode> Descendants(XdmJNode origin, bool includeSelf)
    {
        if (includeSelf)
        {
            yield return origin;
        }

        // An explicit stack of enumerators keeps the depth of the tree off the call stack.
        var stack = new Stack<IEnumerator<XdmJNode>>();
        stack.Push(origin.Children().GetEnumerator());
        try
        {
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                if (!top.MoveNext())
                {
                    top.Dispose();
                    _ = stack.Pop();
                    continue;
                }

                yield return top.Current;
                stack.Push(top.Current.Children().GetEnumerator());
            }
        }
        finally
        {
            while (stack.Count > 0)
            {
                stack.Pop().Dispose();
            }
        }
    }

    private static IEnumerable<XdmJNode> Ancestors(XdmJNode origin, bool includeSelf)
    {
        if (includeSelf)
        {
            yield return origin;
        }

        for (var node = origin.Parent; node is not null; node = node.Parent)
        {
            yield return node;
        }
    }

    // The siblings of a node are the children of its parent; a node of the item axis is not one of them.
    private static List<XdmJNode> Siblings(XdmJNode origin)
    {
        var siblings = new List<XdmJNode>();
        if (origin.Parent is { } parent && !origin.IsItemAxisChild)
        {
            siblings.AddRange(parent.Children());
        }

        return siblings;
    }

    private static IEnumerable<XdmJNode> FollowingSiblings(XdmJNode origin, bool includeSelf)
    {
        if (includeSelf)
        {
            yield return origin;
        }

        var siblings = Siblings(origin);
        for (var i = origin.Position; i < siblings.Count; i++)
        {
            yield return siblings[i];
        }
    }

    private static IEnumerable<XdmJNode> PrecedingSiblings(XdmJNode origin, bool includeSelf)
    {
        if (includeSelf)
        {
            yield return origin;
        }

        var siblings = Siblings(origin);
        for (var i = Math.Min(origin.Position - 1, siblings.Count) - 1; i >= 0; i--)
        {
            yield return siblings[i];
        }
    }

    // The nodes after the origin in document order that are not descendants of it: for the origin and each of its ancestors, the following
    // siblings with their descendants. The item node of a parent is followed by the children of that parent.
    private static IEnumerable<XdmJNode> Following(XdmJNode origin, bool includeSelf)
    {
        if (includeSelf)
        {
            yield return origin;
        }

        for (var node = origin; node is not null; node = node.Parent)
        {
            if (node.Parent is null)
            {
                continue;
            }

            if (node.IsItemAxisChild)
            {
                foreach (var child in node.Parent.Children())
                {
                    foreach (var below in Descendants(child, includeSelf: true))
                    {
                        yield return below;
                    }
                }

                continue;
            }

            foreach (var sibling in FollowingSiblings(node, includeSelf: false))
            {
                foreach (var below in Descendants(sibling, includeSelf: true))
                {
                    yield return below;
                }
            }
        }
    }

    // The reverse of document order: every node before the origin that is not an ancestor of it, nearest first.
    private static IEnumerable<XdmJNode> Preceding(XdmJNode origin, bool includeSelf)
    {
        if (includeSelf)
        {
            yield return origin;
        }

        // Collected in document order, then delivered backwards: the descendants of a preceding sibling come before the next one.
        var forward = new List<XdmJNode>();
        var path = new List<XdmJNode>();
        for (var node = origin; node is not null; node = node.Parent)
        {
            path.Add(node);
        }

        for (var i = path.Count - 1; i >= 0; i--)
        {
            var node = path[i];
            if (node.Parent is null)
            {
                continue;
            }

            foreach (var sibling in PrecedingSiblings(node, includeSelf: false))
            {
                forward.AddRange(Descendants(sibling, includeSelf: true));
            }
        }

        // Within one ancestor level the siblings were collected nearest first, so sort the whole list into document order.
        forward.Sort(static (left, right) => left.CompareDocumentOrder(right));
        for (var i = forward.Count - 1; i >= 0; i--)
        {
            yield return forward[i];
        }
    }
}
