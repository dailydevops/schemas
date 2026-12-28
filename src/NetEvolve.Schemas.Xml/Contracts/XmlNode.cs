namespace NetEvolve.Schemas.Xml.Contracts;

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Dtd.Model;

/// <summary>A handle for one node of an <see cref="XmlTree"/>: the tree and an index. Every member delegates to the tree.</summary>
/// <remarks>
/// Two handles are equal when they have the same tree instance and the same index. Members of <see langword="default"/> throw
/// <see cref="NullReferenceException"/>; check <see cref="IsEmpty"/> first. Hot paths that walk many nodes of one tree should
/// call the tree's accessors directly through <see cref="FirstChild"/> and <see cref="NextSibling"/> batches rather than re-enter.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly struct XmlNode : IEquatable<XmlNode>
{
    private readonly XmlTree? _tree;

    /// <summary>Initializes a new instance of the <see cref="XmlNode"/> struct.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="index">The node index, zero or greater.</param>
    /// <exception cref="ArgumentNullException"><paramref name="tree"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative.</exception>
    public XmlNode(XmlTree tree, int index)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentOutOfRangeException.ThrowIfLessThan(index, 0);
        _tree = tree;
        Index = index;
    }

    /// <summary>Gets the tree, <see langword="null"/> for <see langword="default"/>.</summary>
    public XmlTree? Tree => _tree;

    /// <summary>Gets the node index.</summary>
    public int Index { get; }

    /// <summary>Gets a value indicating whether this is <see langword="default"/>, which stands for no node.</summary>
    public bool IsEmpty => _tree is null;

    /// <summary>Gets the node kind.</summary>
    public XmlNodeKind Kind => _tree!.GetKind(Index);

    /// <summary>Gets the node name.</summary>
    public XmlName Name => _tree!.GetName(Index);

    /// <summary>Gets the parent; empty for the root.</summary>
    public XmlNode Parent => Wrap(_tree!.GetParent(Index));

    /// <summary>Gets the first child; empty for none.</summary>
    public XmlNode FirstChild => Wrap(_tree!.GetFirstChild(Index));

    /// <summary>Gets the next sibling; empty for none.</summary>
    public XmlNode NextSibling => Wrap(_tree!.GetNextSibling(Index));

    /// <summary>Gets the first child in the interchange view, which also holds document type and entity reference nodes; empty for none.</summary>
    /// <remarks>The children of an entity reference node are the nodes of its expansion. Trees without such nodes have the same children in both views.</remarks>
    public XmlNode FirstInterchangeChild => Wrap(_tree!.GetFirstInterchangeChild(Index));

    /// <summary>Gets the next sibling in the interchange view; empty for none.</summary>
    public XmlNode NextInterchangeSibling => Wrap(_tree!.GetNextInterchangeSibling(Index));

    /// <summary>Gets the parent in the interchange view, so the entity reference node for a node of an expansion; empty for the root.</summary>
    public XmlNode InterchangeParent => Wrap(_tree!.GetInterchangeParent(Index));

    /// <summary>Gets the public identifier of a document type node; <see langword="null"/> for other nodes and when the declaration has none.</summary>
    public string? PublicId => _tree!.GetPublicId(Index);

    /// <summary>Gets the system identifier of a document type node; <see langword="null"/> for other nodes and when the declaration has none.</summary>
    public string? SystemId => _tree!.GetSystemId(Index);

    /// <summary>Gets the first attribute; empty for none.</summary>
    public XmlNode FirstAttribute => Wrap(_tree!.GetFirstAttribute(Index));

    /// <summary>Gets the next attribute; empty for none.</summary>
    public XmlNode NextAttribute => Wrap(_tree!.GetNextAttribute(Index));

    /// <summary>Gets the first in-scope namespace node; empty for none.</summary>
    /// <remarks>An element without own namespace declarations shares the namespace nodes of its nearest ancestor that declares, so the <see cref="Parent"/> of a namespace node is that ancestor, not necessarily the element it was reached from.</remarks>
    public XmlNode FirstNamespace => Wrap(_tree!.GetFirstNamespace(Index));

    /// <summary>Gets the next in-scope namespace node; empty for none.</summary>
    public XmlNode NextNamespace => Wrap(_tree!.GetNextNamespace(Index));

    /// <summary>Gets the declared type of an attribute node (including <see cref="DtdAttributeType.Id"/>); <see langword="null"/> for other nodes, an undeclared attribute, and a tree built without DTD processing.</summary>
    public DtdAttributeType? AttributeType => _tree!.GetAttributeType(Index);

    /// <summary>Gets a value indicating whether the document specified the node; <see langword="false"/> only for an attribute that was added from the default of its attribute definition.</summary>
    public bool IsSpecified => _tree!.GetIsSpecified(Index);

    /// <summary>Gets the string value.</summary>
    public string StringValue => _tree!.GetStringValue(Index);

    /// <summary>Copies the string value into a buffer without building an intermediate string for document and element nodes.</summary>
    /// <param name="destination">The buffer that receives the characters.</param>
    /// <param name="charsWritten">The number of characters written; zero when the buffer is too small.</param>
    /// <returns><see langword="true"/> when the whole string value fit into <paramref name="destination"/>; otherwise <see langword="false"/> and nothing is written.</returns>
    public bool TryCopyStringValue(Span<char> destination, out int charsWritten) =>
        _tree!.TryCopyStringValue(Index, destination, out charsWritten);

    /// <summary>Gets the base URI, <see langword="null"/> when there is none.</summary>
    /// <remarks>Also <see langword="null"/> when <see cref="Uri"/> cannot hold the value, for example beyond its length limit; <see cref="BaseUriString"/> still reports it.</remarks>
    public Uri? BaseUri => _tree!.GetBaseUri(Index);

    /// <summary>Gets the document URI, <see langword="null"/> when there is none.</summary>
    /// <remarks>Also <see langword="null"/> when <see cref="Uri"/> cannot hold the value, for example beyond its length limit; <see cref="DocumentUriString"/> still reports it.</remarks>
    public Uri? DocumentUri => _tree!.GetDocumentUri(Index);

#pragma warning disable CA1056 // #2448: the text form exists for values System.Uri cannot hold.
    /// <summary>Gets the base URI as text, <see langword="null"/> when there is none.</summary>
    /// <remarks>
    /// The value is the one as written or resolved (system identifier, <c>xml:base</c>, entity base URIs), without
    /// <see cref="Uri"/> normalization or length limit. A relative identifier is returned as given.
    /// </remarks>
    public string? BaseUriString => _tree!.GetBaseUriString(Index);

    /// <summary>Gets the document URI as text, <see langword="null"/> when there is none.</summary>
    /// <remarks>
    /// The value is the one as written, without <see cref="Uri"/> normalization or length limit. A relative identifier
    /// is returned as given.
    /// </remarks>
    public string? DocumentUriString => _tree!.GetDocumentUriString(Index);
#pragma warning restore CA1056

    /// <summary>Compares this node with another in document order; nodes of different trees order by <see cref="XmlTree.TreeId"/>.</summary>
    /// <param name="other">The other node.</param>
    /// <returns>Less than zero when this node comes first, zero when both are the same node, greater than zero otherwise.</returns>
    public int CompareDocumentOrder(XmlNode other) =>
        ReferenceEquals(_tree, other._tree)
            ? _tree!.CompareDocumentOrder(Index, other.Index)
            : _tree!.TreeId.CompareTo(other._tree!.TreeId);

    /// <inheritdoc />
    public bool Equals(XmlNode other) => ReferenceEquals(_tree, other._tree) && Index == other.Index;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XmlNode other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => unchecked((RuntimeHelpers.GetHashCode(_tree) * 31) + Index);

    /// <summary>Determines whether two handles denote the same node.</summary>
    /// <param name="left">The first handle.</param>
    /// <param name="right">The second handle.</param>
    /// <returns><see langword="true"/> when equal.</returns>
    public static bool operator ==(XmlNode left, XmlNode right) => left.Equals(right);

    /// <summary>Determines whether two handles denote different nodes.</summary>
    /// <param name="left">The first handle.</param>
    /// <param name="right">The second handle.</param>
    /// <returns><see langword="true"/> when different.</returns>
    public static bool operator !=(XmlNode left, XmlNode right) => !left.Equals(right);

    private XmlNode Wrap(int index) => index < 0 ? default : new XmlNode(_tree!, index);
}
