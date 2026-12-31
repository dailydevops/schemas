namespace NetEvolve.Schemas.XPath.Xdm.Nodes;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A JNode of the data model (XPath 4.0; Data Model 4.0, "JNodes"): a value together with its place in a tree of maps, arrays, and
/// sequences. It has three properties: <c>jvalue</c> (any value, including the empty sequence), <c>jkey</c> (an atomic item, absent
/// for the root), and <c>jparent</c> (a JNode, absent for the root). Immutable; the children are produced on demand from the value and
/// never stored, so the same map or array can be part of many trees without a copy.
/// </summary>
/// <remarks>
/// <para>
/// Identity is a value: two JNodes are the same node when they belong to the same tree (the root was created once) and the keys from
/// the root to each of them are the same keys (<c>fn:atomic-equal</c>, as for map keys). Two navigations to the same member therefore
/// give the same node, and two roots over the same value are different nodes.
/// </para>
/// <para>
/// Document order within a tree is the order of the positions of the ancestors-or-self from the root, with the parent before its
/// children and every descendant of a child before the next sibling. Trees order by the identity of the tree and never interleave
/// (decision 4 of #3011).
/// </para>
/// <para>
/// A JNode reached by the <c>item</c> axis is not a child of its parent: it takes the position slot zero, after the parent and before
/// the first child, and it is never the same node as a child with the same key (the child has the member as its value, the item
/// node the value of the parent). Limitation: the draft says that a non-root JNode is identical to another when the parents are
/// identical and the keys are equal; applied literally that makes the item node of an array JNode the same node as its first
/// member, which contradicts the ordering rule, so the ordering rule wins here.
/// </para>
/// </remarks>
internal sealed class XdmJNode
{
    private static long s_nextTreeId;

    private XdmJNode(
        XdmJNode? parent,
        XdmItem? key,
        XdmSequence value,
        long treeId,
        int position,
        int depth,
        bool isItemAxisChild = false
    )
    {
        Parent = parent;
        Key = key;
        Value = value;
        TreeId = treeId;
        Position = position;
        Depth = depth;
        IsItemAxisChild = isItemAxisChild;
    }

    /// <summary>Gets the parent (<c>jparent</c>), <see langword="null"/> for a root.</summary>
    internal XdmJNode? Parent { get; }

    /// <summary>Gets the key (<c>jkey</c>), <see langword="null"/> for a root other than a copy of a child.</summary>
    internal XdmItem? Key { get; }

    /// <summary>Gets the value (<c>jvalue</c>).</summary>
    internal XdmSequence Value { get; }

    /// <summary>Gets the number that tells the trees apart; every root gets its own.</summary>
    internal long TreeId { get; }

    /// <summary>Gets the one-based position among the children of the parent, zero for a root.</summary>
    internal int Position { get; }

    /// <summary>Gets a value indicating whether the node was reached by the <c>item</c> axis: its parent is the origin, but it is not a child of it.</summary>
    internal bool IsItemAxisChild { get; }

    /// <summary>Gets the number of ancestors, zero for a root.</summary>
    internal int Depth { get; }

    /// <summary>Gets a value indicating whether the node has no parent.</summary>
    internal bool IsRoot => Parent is null;

    /// <summary>Gets the kind that the value determines.</summary>
    internal XPathJNodeKind Kind
    {
        get
        {
            var count = Value.Count;
            if (count == 0)
            {
                return XPathJNodeKind.Leaf;
            }

            if (count > 1)
            {
                return XPathJNodeKind.Sequence;
            }

            var only = Value[0];
            return XdmArray.TryGet(only, out _) ? XPathJNodeKind.Array
                : XdmMap.TryRead(Value, out _) ? XPathJNodeKind.Map
                : XPathJNodeKind.Leaf;
        }
    }

    /// <summary>Creates a root: a node with a new identity.</summary>
    /// <param name="value">The value.</param>
    /// <param name="key">The key, which only the copy that <c>xsl:copy</c> makes of a child keeps (XSLT 4.0 draft, "Shallow Copy: JNodes").</param>
    /// <returns>The root.</returns>
    internal static XdmJNode CreateRoot(in XdmSequence value, XdmItem? key = null) =>
        new(null, key, value.Materialize(), Interlocked.Increment(ref s_nextTreeId), 0, 0);

    /// <summary>Produces the children (<c>j-children</c>): one for each member of an array (key: the position), for each entry of a map in map order (key: the key), and for each item of a sequence of two or more items (key: the position); none for a leaf.</summary>
    /// <returns>The children in document order.</returns>
    internal IEnumerable<XdmJNode> Children()
    {
        var count = Value.Count;
        if (count == 0)
        {
            yield break;
        }

        if (count > 1)
        {
            for (var i = 0; i < count; i++)
            {
                yield return Child(XdmItem.FromInteger(i + 1), XdmSequence.Create(Value[i]), i + 1);
            }

            yield break;
        }

        var only = Value[0];
        if (XdmArray.TryGet(only, out var array))
        {
            for (var i = 0; i < array!.Size; i++)
            {
                yield return Child(XdmItem.FromInteger(i + 1), array[i], i + 1);
            }
        }
        else if (XdmMap.TryRead(Value, out var map))
        {
            var entries = map!.Entries();
            for (var i = 0; i < entries.Length; i++)
            {
                yield return Child(entries[i].Key, entries[i].Value, i + 1);
            }
        }
    }

    /// <summary>Produces the nodes of the <c>item</c> axis: for a sequence of two or more items the children; for an empty value none; otherwise one node with the key one, the value of this node, and this node as parent, which is not a child.</summary>
    /// <returns>The nodes in document order.</returns>
    internal IEnumerable<XdmJNode> ItemAxis()
    {
        var count = Value.Count;
        if (count == 0)
        {
            yield break;
        }

        if (count > 1)
        {
            foreach (var child in Children())
            {
                yield return child;
            }

            yield break;
        }

        yield return new XdmJNode(this, XdmItem.FromInteger(1), Value, TreeId, 0, Depth + 1, isItemAxisChild: true);
    }

    /// <summary>Determines whether another node is the same node (the <see langword="is"/> operator).</summary>
    /// <param name="other">The other node.</param>
    /// <returns><see langword="true"/> when both are the same node.</returns>
    internal bool IsSameNode(XdmJNode other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (TreeId != other.TreeId || Depth != other.Depth)
        {
            return false;
        }

        // The depth is the same, so both chains end at the root at the same step; the keys decide.
        var left = this;
        var right = other;
        while (left.Parent is not null)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left.IsItemAxisChild != right.IsItemAxisChild || !MapKeys.SameKey(left.Key!.Value, right.Key!.Value))
            {
                return false;
            }

            left = left.Parent;
            right = right.Parent!;
        }

        return true;
    }

    /// <summary>
    /// Builds the id of <c>fn:generate-id</c> (Functions and Operators 4.0): <c>j</c>, the number of the tree, and for each step from the root <c>c</c> and the position among
    /// the children, or <c>i</c> for the node of the item axis. The id consists of ASCII letters and digits, starts with a letter, and differs from every id of an XNode,
    /// which starts with <c>d</c>. Two nodes have the same id exactly when they are the same node, because the position of a child identifies it among its siblings.
    /// </summary>
    /// <returns>The id.</returns>
    internal string GenerateId()
    {
        var steps = new List<string>();
        for (var node = this; node.Parent is not null; node = node.Parent)
        {
            steps.Add(node.IsItemAxisChild ? "i" : "c" + node.Position.ToString(CultureInfo.InvariantCulture));
        }

        var builder = new StringBuilder("j").Append(TreeId.ToString(CultureInfo.InvariantCulture));
        for (var i = steps.Count - 1; i >= 0; i--)
        {
            _ = builder.Append(steps[i]);
        }

        return builder.ToString();
    }

    /// <summary>Gets the hash code that agrees with <see cref="IsSameNode"/>.</summary>
    /// <returns>The hash code.</returns>
    internal int GetIdentityHash()
    {
        var hash = TreeId.GetHashCode();
        for (var node = this; node.Parent is not null; node = node.Parent)
        {
            hash = unchecked((hash * 31) + MapKeys.Hash(node.Key!.Value) + (node.IsItemAxisChild ? 1 : 0));
        }

        return hash;
    }

    /// <summary>Compares this node with another in document order.</summary>
    /// <param name="other">The other node.</param>
    /// <returns>Less than zero when this node comes first, zero for the same node, greater than zero otherwise.</returns>
    internal int CompareDocumentOrder(XdmJNode other)
    {
        if (ReferenceEquals(this, other))
        {
            return 0;
        }

        if (TreeId != other.TreeId)
        {
            return TreeId.CompareTo(other.TreeId);
        }

        // Bring the deeper node up to the depth of the other; the nodes meet at their closest common ancestor.
        var left = this;
        var right = other;
        var leftClimbed = false;
        var rightClimbed = false;
        while (left.Depth > right.Depth)
        {
            leftClimbed = true;
            left = left.Parent!;
        }

        while (right.Depth > left.Depth)
        {
            rightClimbed = true;
            right = right.Parent!;
        }

        if (left.IsSameNode(right))
        {
            // One node is an ancestor-or-self of the other: the ancestor comes first.
            return !leftClimbed && !rightClimbed ? 0
                : !leftClimbed ? -1
                : 1;
        }

        while (!left.Parent!.IsSameNode(right.Parent!))
        {
            left = left.Parent!;
            right = right.Parent!;
        }

        // Siblings: the item node has the position zero, before the first child.
        return left.Position.CompareTo(right.Position);
    }

    private XdmJNode Child(in XdmItem key, in XdmSequence value, int position) =>
        new(this, key, value.Materialize(), TreeId, position, Depth + 1);
}
