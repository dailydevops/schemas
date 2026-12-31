namespace NetEvolve.Schemas.XPath.Xdm.Nodes;

using System;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>A thin adapter over a node of the document model that adds the data model accessors XPath needs.</summary>
/// <remarks>
/// Limitation: nothing is annotated until schema-aware processing exists, so the annotation is the untyped default. A namespace node of the
/// document model is a row that an element shares with the elements below it that declare nothing, so the row alone does not tell the
/// element a namespace node belongs to; the node carries that element when it is not the parent of the row. The implicit <c>xml</c>
/// namespace node has no row at all: it is the element it belongs to, marked.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly struct XPathNode : IEquatable<XPathNode>
{
    /// <summary>Initializes a new instance of the <see cref="XPathNode"/> struct.</summary>
    /// <param name="node">The node of the document model.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="node"/> is <see langword="default"/>.</exception>
    public XPathNode(XmlNode node)
    {
        ArgumentNullException.ThrowIfNull(node.Tree);

        Node = node;
    }

    // The owner of a namespace node, zero for every other node and for a namespace node of the element that holds its row:
    // above zero the index of the owner element plus one, below zero the implicit xml node of the element with the index
    // minus the value minus one (its Node is that element).
    private readonly int _owner;

    private XPathNode(XmlNode node, int owner)
    {
        Node = node;
        _owner = owner;
    }

    /// <summary>Creates the namespace node of an element from a namespace row of the document model.</summary>
    /// <param name="row">The namespace row.</param>
    /// <param name="element">The index of the element the namespace node is reached from.</param>
    /// <returns>The namespace node; it equals the node made of the row alone when the element holds the row.</returns>
    internal static XPathNode NamespaceOf(XmlNode row, int element) =>
        new(row, row.Parent.Index == element ? 0 : element + 1);

    /// <summary>Creates the implicit <c>xml</c> namespace node of an element.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The namespace node.</returns>
    internal static XPathNode ImplicitXmlOf(XmlNode element) => new(element, -(element.Index + 1));

    /// <summary>Creates a node from the parts that <see cref="OwnerPart"/> and <see cref="Node"/> hold.</summary>
    /// <param name="node">The node of the document model.</param>
    /// <param name="ownerPart">The owner part.</param>
    /// <returns>The node.</returns>
    internal static XPathNode FromParts(XmlNode node, int ownerPart) => new(node, ownerPart);

    /// <summary>Gets the owner part, zero for a node that is no namespace node of another element than the parent of its row.</summary>
    internal int OwnerPart => _owner;

    /// <summary>Gets a value indicating whether this is the implicit <c>xml</c> namespace node, which has no row.</summary>
    internal bool IsImplicitXml => _owner < 0;

    /// <summary>Gets the index of the element that this namespace node belongs to, or <c>-1</c> for another kind of node.</summary>
    internal int OwnerElement =>
        _owner < 0 ? -_owner - 1
        : _owner > 0 ? _owner - 1
        : Node.Kind == XmlNodeKind.Namespace ? Node.Parent.Index
        : -1;

    /// <summary>Gets the node of the document model; for the implicit <c>xml</c> namespace node, the element it belongs to.</summary>
    public XmlNode Node { get; }

    /// <summary>Gets the tree the node belongs to, <see langword="null"/> for <see langword="default"/>.</summary>
    public XmlTree? Tree => Node.Tree;

    /// <summary>Gets the node kind.</summary>
    public XdmNodeKind Kind => _owner < 0 ? XdmNodeKind.Namespace : (XdmNodeKind)(int)Node.Kind;

    /// <summary>
    /// Gets the type annotation: <c>xs:untyped</c> for documents and elements, <c>xs:untypedAtomic</c> for attributes and text,
    /// and <c>xs:string</c> for the remaining kinds, whose typed value is a string.
    /// </summary>
    public XdmTypeId TypeAnnotation
    {
        get
        {
            // The kind is a virtual call on the tree: read it once.
            var kind = Kind;
            return kind is XdmNodeKind.Document or XdmNodeKind.Element ? XdmTypeId.Untyped
                : kind is XdmNodeKind.Attribute or XdmNodeKind.Text ? XdmTypeId.UntypedAtomic
                : XdmTypeId.XsString;
        }
    }

    /// <summary>Determines whether another node is the same node (the <see langword="is"/> operator).</summary>
    /// <param name="other">The other node.</param>
    /// <returns><see langword="true"/> when both are the same node.</returns>
    public bool IsSameNode(in XPathNode other) => Node == other.Node && _owner == other._owner;

    /// <summary>Compares this node with another in document order; nodes of different trees order stably by tree.</summary>
    /// <param name="other">The other node.</param>
    /// <returns>Less than zero when this node comes first, zero when both are the same node, greater than zero otherwise.</returns>
    public int CompareDocumentOrder(in XPathNode other) =>
        _owner == 0 && other._owner == 0 ? Node.CompareDocumentOrder(other.Node) : CompareWithOwners(other);

    // A namespace node comes after its element and before the attributes and the children of it; the namespace nodes of one element are
    // in the order of their rows and the implicit xml node is the last. Another tree orders as the document model orders it.
    private int CompareWithOwners(in XPathNode other)
    {
        if (!ReferenceEquals(Node.Tree, other.Node.Tree))
        {
            return Node.CompareDocumentOrder(other.Node);
        }

        var (anchor, phase, position) = OrderKey(this);
        var (otherAnchor, otherPhase, otherPosition) = OrderKey(other);
        var result = anchor.CompareTo(otherAnchor);
        result = result != 0 ? result : phase.CompareTo(otherPhase);
        return result != 0 ? result : position.CompareTo(otherPosition);
    }

    private static (int Anchor, int Phase, int Position) OrderKey(in XPathNode node) =>
        node.OwnerElement is var owner && owner >= 0
            ? (owner, 1, node._owner < 0 ? int.MaxValue : node.Node.Index)
            : (node.Node.Index, 0, 0);

    /// <inheritdoc />
    public bool Equals(XPathNode other) => Node == other.Node && _owner == other._owner;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XPathNode other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        _owner == 0 ? Node.GetHashCode() : unchecked((Node.GetHashCode() * 31) + _owner);

    /// <summary>Determines whether two nodes are equal.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when equal.</returns>
    public static bool operator ==(XPathNode left, XPathNode right) => left.Equals(right);

    /// <summary>Determines whether two nodes differ.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when different.</returns>
    public static bool operator !=(XPathNode left, XPathNode right) => !left.Equals(right);
}
