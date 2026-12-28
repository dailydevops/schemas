namespace NetEvolve.Schemas.Xml.Contracts;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Xml.Dtd.Model;

/// <summary>
/// An immutable tree of nodes addressed by index; <see cref="XmlNode"/> is the allocation-free handle over it. The immutable
/// arena of XML-12 derives from this class; only this assembly can derive, so immutability and safe concurrent reads hold.
/// </summary>
/// <remarks>
/// Index 0 is the document node. Accessors return <see cref="NoNode"/> where a node does not exist. Attribute and namespace
/// nodes are reached through their own first and next accessors; they are never children. A namespace node's name holds its
/// prefix in <see cref="XmlName.Local"/>, and its string value is the namespace URI.
/// </remarks>
public abstract class XmlTree
{
    /// <summary>The index that stands for no node.</summary>
    public const int NoNode = -1;

    private static long s_nextTreeId;

    /// <summary>Initializes a new instance of the <see cref="XmlTree"/> class.</summary>
    private protected XmlTree() => TreeId = Interlocked.Increment(ref s_nextTreeId);

    /// <summary>Gets the key that orders the nodes of different trees: stable, implementation-defined, and unique per tree.</summary>
    public long TreeId { get; }

    /// <summary>Gets the document node.</summary>
    public XmlNode Document => new(this, 0);

    /// <summary>Gets the name table that resolves the handles of every name in this tree.</summary>
    public abstract XmlNameTable Names { get; }

    /// <summary>Gets the unparsed entity declarations of the document, empty without a doctype handler.</summary>
    public abstract IReadOnlyList<XmlUnparsedEntity> UnparsedEntities { get; }

    /// <summary>Gets the XML version of the document: the version of its XML declaration, <c>1.0</c> without one.</summary>
    /// <remarks>A tree that keeps the declared version overrides this property; an implementer that does not is unaffected and reports <c>1.0</c>. Only the reader with <see cref="XmlReaderOptions.Xml11Processing"/> can produce <c>1.1</c>.</remarks>
    public virtual string Version => "1.0";

    /// <summary>Gets the names of the parsed general entities declared in the document type declaration, empty by default and without a doctype handler.</summary>
    /// <remarks>A parsed entity is any general entity without a notation. A tree that keeps these names lets a check tell a parsed from an undeclared entity; an implementer that does not override this property is unaffected.</remarks>
    public virtual IReadOnlyList<string> ParsedEntityNames => [];

    /// <summary>Gets the notation declarations of the document, empty without a doctype handler.</summary>
    public abstract IReadOnlyList<XmlNotation> Notations { get; }

    /// <summary>Gets the kind of a node.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The kind.</returns>
    protected internal abstract XmlNodeKind GetKind(int index);

    /// <summary>Gets the name of a node: element and attribute names, the target of a processing instruction in <see cref="XmlName.Local"/>, the prefix of a namespace node in <see cref="XmlName.Local"/>, and <see langword="default"/> otherwise.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The name.</returns>
    protected internal abstract XmlName GetName(int index);

    /// <summary>Gets the parent of a node; the owner element for an attribute or namespace node.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The parent index, <see cref="NoNode"/> for the root.</returns>
    protected internal abstract int GetParent(int index);

    /// <summary>Gets the first child of a document or element node.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The child index, <see cref="NoNode"/> for none.</returns>
    protected internal abstract int GetFirstChild(int index);

    /// <summary>Gets the next sibling of a child node.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The sibling index, <see cref="NoNode"/> for none.</returns>
    protected internal abstract int GetNextSibling(int index);

    /// <summary>Gets the first child of a node in the interchange view, which includes document type and entity reference nodes.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The child index, <see cref="NoNode"/> for none.</returns>
    /// <remarks>The default implementation is <see cref="GetFirstChild(int)"/>: a tree without such nodes has one view.</remarks>
    protected internal virtual int GetFirstInterchangeChild(int index) => GetFirstChild(index);

    /// <summary>Gets the next sibling of a node in the interchange view.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The sibling index, <see cref="NoNode"/> for none.</returns>
    /// <remarks>The default implementation is <see cref="GetNextSibling(int)"/>.</remarks>
    protected internal virtual int GetNextInterchangeSibling(int index) => GetNextSibling(index);

    /// <summary>Gets the parent of a node in the interchange view: the entity reference node that holds an expansion node.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The parent index, <see cref="NoNode"/> for the root.</returns>
    /// <remarks>The default implementation is <see cref="GetParent(int)"/>.</remarks>
    protected internal virtual int GetInterchangeParent(int index) => GetParent(index);

    /// <summary>Gets the public identifier of a document type node.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The identifier, <see langword="null"/> for a node of another kind and for a declaration without one.</returns>
    protected internal virtual string? GetPublicId(int index) => null;

    /// <summary>Gets the system identifier of a document type node.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The identifier, <see langword="null"/> for a node of another kind and for a declaration without one.</returns>
    protected internal virtual string? GetSystemId(int index) => null;

    /// <summary>Gets the first attribute of an element node.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The attribute index, <see cref="NoNode"/> for none.</returns>
    protected internal abstract int GetFirstAttribute(int index);

    /// <summary>Gets the next attribute of an attribute node, in source order.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The attribute index, <see cref="NoNode"/> for none.</returns>
    protected internal abstract int GetNextAttribute(int index);

    /// <summary>Gets the first in-scope namespace node of an element node.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The namespace node index, <see cref="NoNode"/> for none.</returns>
    protected internal abstract int GetFirstNamespace(int index);

    /// <summary>Gets the next in-scope namespace node of a namespace node.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The namespace node index, <see cref="NoNode"/> for none.</returns>
    protected internal abstract int GetNextNamespace(int index);

    /// <summary>Gets the declared type of an attribute node: the type of its attribute definition in the document type declaration.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The type, or <see langword="null"/> for a node that is not an attribute, an attribute that no definition covers, and a tree without declarations.</returns>
    protected internal virtual DtdAttributeType? GetAttributeType(int index) => null;

    /// <summary>Gets whether the document specified a node; <see langword="false"/> only for an attribute that was added from the default of its definition.</summary>
    /// <param name="index">The node index.</param>
    /// <returns><see langword="true"/> when the document specified the node.</returns>
    protected internal virtual bool GetIsSpecified(int index) => true;

    /// <summary>Gets the string value of a node as defined by the data model.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The string value.</returns>
    protected internal abstract string GetStringValue(int index);

    /// <summary>Copies the string value of a node into a caller-provided buffer.</summary>
    /// <param name="index">The node index.</param>
    /// <param name="destination">The buffer that receives the characters.</param>
    /// <param name="charsWritten">The number of characters written; zero when the buffer is too small.</param>
    /// <returns><see langword="true"/> when the whole string value fit into <paramref name="destination"/>; otherwise <see langword="false"/> and nothing is written.</returns>
    /// <remarks>The default implementation copies <see cref="GetStringValue(int)"/>; a tree that can slice its text overrides it without allocating.</remarks>
    protected internal virtual bool TryCopyStringValue(int index, Span<char> destination, out int charsWritten)
    {
        var value = GetStringValue(index);
        if (value.Length > destination.Length)
        {
            charsWritten = 0;
            return false;
        }

        value.AsSpan().CopyTo(destination);
        charsWritten = value.Length;
        return true;
    }

    /// <summary>Gets the base URI of a node.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The base URI, <see langword="null"/> when there is none.</returns>
    /// <remarks><see cref="XmlNode.BaseUriString"/> of a custom tree reports the <see cref="Uri.OriginalString"/> of this value.</remarks>
    protected internal abstract Uri? GetBaseUri(int index);

    /// <summary>Gets the document URI of a document node.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The document URI, <see langword="null"/> when there is none.</returns>
    /// <remarks><see cref="XmlNode.DocumentUriString"/> of a custom tree reports the <see cref="Uri.OriginalString"/> of this value.</remarks>
    protected internal abstract Uri? GetDocumentUri(int index);

    // The base URI as written: the string stays independent of the length and normalization limits of System.Uri.
    internal virtual string? GetBaseUriString(int index) => GetBaseUri(index)?.OriginalString;

    // The document URI as written.
    internal virtual string? GetDocumentUriString(int index) => GetDocumentUri(index)?.OriginalString;

    /// <summary>Compares two nodes of this tree in document order; an element precedes its namespace nodes, attributes, and children.</summary>
    /// <param name="first">The index of the first node.</param>
    /// <param name="second">The index of the second node.</param>
    /// <returns>Less than zero when the first node precedes the second, zero when they are the same node, greater than zero otherwise.</returns>
    protected internal abstract int CompareDocumentOrder(int first, int second);
}
