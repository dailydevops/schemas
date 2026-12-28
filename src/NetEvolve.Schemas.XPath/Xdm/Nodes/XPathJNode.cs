namespace NetEvolve.Schemas.XPath.Xdm.Nodes;

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.XPath.Xdm.Values;

// The public surface of decision 1 of #3011 (D3) lists no equality operators for this type; adding them is a public API decision of its own, so CA2231 and CA1815 are suppressed here.
#pragma warning disable CA2231, CA1815
/// <summary>
/// A JNode (XPath 4.0; Data Model 4.0, "JNodes"): a read-only view of a value together with its key and parent in a tree of maps,
/// arrays, and sequences. It is a node of its own model and not an <see cref="XPathNode"/>: <see cref="XdmItem.IsNode"/> stays
/// <see langword="false"/> for it.
/// </summary>
/// <remarks>
/// Identity: two roots are the same node only when they are the same root; a child is the same node as another when both have the
/// same parent and the same key. Limitation: <see langword="default"/> is no JNode; every member but <see cref="Equals(XPathJNode)"/>
/// and <see cref="GetHashCode"/> throws for it.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly struct XPathJNode : IEquatable<XPathJNode>
{
    private readonly XdmJNode? _node;

    internal XPathJNode(XdmJNode node) => _node = node;

    /// <summary>Gets a value indicating whether the node has no parent.</summary>
    /// <exception cref="InvalidOperationException">The structure is <see langword="default"/>.</exception>
    public bool IsRoot => Node.IsRoot;

    /// <summary>Gets the parent (<c>jparent</c>), <see langword="null"/> for a root.</summary>
    /// <exception cref="InvalidOperationException">The structure is <see langword="default"/>.</exception>
    public XPathJNode? Parent => Node.Parent is { } parent ? new XPathJNode(parent) : null;

    /// <summary>Gets the key (<c>jkey</c>): the key of the entry of a map, the one-based position in an array or a sequence; <see langword="null"/> for a root, unless the root is the copy that <c>xsl:copy</c> makes of a child.</summary>
    /// <exception cref="InvalidOperationException">The structure is <see langword="default"/>.</exception>
    public XdmItem? Key => Node.Key;

    /// <summary>Gets the value (<c>jvalue</c>).</summary>
    /// <exception cref="InvalidOperationException">The structure is <see langword="default"/>.</exception>
    public XdmSequence Value => Node.Value;

    /// <summary>Gets the kind, which the value determines.</summary>
    /// <exception cref="InvalidOperationException">The structure is <see langword="default"/>.</exception>
    public XPathJNodeKind Kind => Node.Kind;

    internal XdmJNode Node =>
        _node ?? throw new InvalidOperationException("The structure is default; it is not a JNode.");

    /// <summary>Creates a root JNode (<c>fn:jtree</c>).</summary>
    /// <param name="value">The value the root wraps.</param>
    /// <returns>A new root with its own identity: two roots over the same value are different nodes.</returns>
    public static XPathJNode Create(in XdmSequence value) => new(XdmJNode.CreateRoot(in value));

    /// <summary>Determines whether another node is the same node (the <see langword="is"/> operator).</summary>
    /// <param name="other">The other node.</param>
    /// <returns><see langword="true"/> when both are the same node.</returns>
    /// <exception cref="InvalidOperationException">One of the structures is <see langword="default"/>.</exception>
    public bool IsSameNode(in XPathJNode other) => Node.IsSameNode(other.Node);

    /// <summary>Compares this node with another in document order; nodes of different trees order stably by tree, which is implementation-dependent.</summary>
    /// <param name="other">The other node.</param>
    /// <returns>Less than zero when this node comes first, zero when both are the same node, greater than zero otherwise.</returns>
    /// <exception cref="InvalidOperationException">One of the structures is <see langword="default"/>.</exception>
    public int CompareDocumentOrder(in XPathJNode other) => Node.CompareDocumentOrder(other.Node);

    /// <summary>Produces the children (<c>j-children</c>) in document order; they are built when they are read.</summary>
    /// <returns>The children: none for a leaf.</returns>
    /// <exception cref="InvalidOperationException">The structure is <see langword="default"/>.</exception>
    public IEnumerable<XPathJNode> Children()
    {
        foreach (var child in Node.Children())
        {
            yield return new XPathJNode(child);
        }
    }

    /// <inheritdoc />
    public bool Equals(XPathJNode other) =>
        _node is null ? other._node is null : other._node is not null && _node.IsSameNode(other._node);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XPathJNode other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => _node?.GetIdentityHash() ?? 0;
}
#pragma warning restore CA2231, CA1815
