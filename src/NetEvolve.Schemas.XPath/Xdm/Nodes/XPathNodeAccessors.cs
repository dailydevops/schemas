namespace NetEvolve.Schemas.XPath.Xdm.Nodes;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The data model accessors over <see cref="XPathNode"/>: name, parent, children, attributes, base URI, string value, and typed value.</summary>
/// <remarks>
/// Navigation accessors return <see langword="default"/> for no node; test it with <see cref="IsEmpty"/>. The accessors
/// <see cref="Name"/>, <see cref="Parent"/>, <see cref="FirstChild"/>, <see cref="StringValue"/>, and <see cref="BaseUri"/>
/// require a non-empty node: check <see cref="IsEmpty"/> first, because the result for <see langword="default"/> is unspecified. Limitations: the
/// string value of a document or element is built as one string because the document model
/// offers no span accessor for it.
/// </remarks>
internal static class XPathNodeAccessors
{
    /// <summary>Determines whether the node is <see langword="default"/>, which stands for no node.</summary>
    /// <param name="node">The node.</param>
    /// <returns><see langword="true"/> for no node.</returns>
    public static bool IsEmpty(this in XPathNode node) => node.Node.IsEmpty;

    /// <summary>Gets the node name: element and attribute names, the target of a processing instruction in the local part.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The name, <see langword="default"/> for the other kinds.</returns>
    /// <remarks>The implicit <c>xml</c> namespace node has the prefix as its local name when the name table of the tree holds it, otherwise it has none; use <see cref="NamespacePrefix"/> for the text.</remarks>
    public static XmlName Name(this in XPathNode node) =>
        node.IsImplicitXml
            ? new XmlName(
                default,
                node.Node.Tree!.Names.TryGet(ImplicitXmlPrefix, out var symbol) ? symbol : default,
                default
            )
            : node.Node.Name;

    /// <summary>The prefix of the implicit <c>xml</c> namespace node.</summary>
    internal const string ImplicitXmlPrefix = "xml";

    /// <summary>The namespace name that the implicit <c>xml</c> namespace node binds.</summary>
    internal const string ImplicitXmlNamespace = "http://www.w3.org/XML/1998/namespace";

    /// <summary>Gets the prefix of a namespace node, which is its name; the zero-length string for the default namespace.</summary>
    /// <param name="node">The namespace node.</param>
    /// <returns>The prefix.</returns>
    public static string NamespacePrefix(this in XPathNode node)
    {
        if (node.IsImplicitXml)
        {
            return ImplicitXmlPrefix;
        }

        var local = node.Node.Name.Local;
        return local.IsEmpty ? string.Empty : node.Node.Tree!.Names.GetString(local);
    }

    /// <summary>Gets the parent; the owner element for an attribute and for a namespace node.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The parent, <see langword="default"/> for the root.</returns>
    public static XPathNode Parent(this in XPathNode node) =>
        node.OwnerPart == 0 ? Wrap(node.Node.Parent) : new XPathNode(new XmlNode(node.Node.Tree!, node.OwnerElement));

    /// <summary>Gets the first child.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The child, <see langword="default"/> for none.</returns>
    public static XPathNode FirstChild(this in XPathNode node) =>
        node.IsImplicitXml ? default : Wrap(node.Node.FirstChild);

    /// <summary>Gets the next sibling of a child node.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The sibling, <see langword="default"/> for none.</returns>
    public static XPathNode NextSibling(this in XPathNode node) =>
        node.IsImplicitXml ? default : Wrap(node.Node.NextSibling);

    /// <summary>Gets the first attribute of an element.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The attribute, <see langword="default"/> for none.</returns>
    public static XPathNode FirstAttribute(this in XPathNode node) =>
        node.IsImplicitXml ? default : Wrap(node.Node.FirstAttribute);

    /// <summary>Gets the next attribute of an attribute node.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The attribute, <see langword="default"/> for none.</returns>
    public static XPathNode NextAttribute(this in XPathNode node) =>
        node.IsImplicitXml ? default : Wrap(node.Node.NextAttribute);

    /// <summary>Gets the first in-scope namespace node of an element.</summary>
    /// <param name="node">The node.</param>
    /// <param name="includeImplicitXml">Whether the implicit <c>xml</c> namespace node counts, which the element has when it declares no such binding.</param>
    /// <returns>The namespace node, <see langword="default"/> for none; the node belongs to <paramref name="node"/> even where the row it stands for is shared with another element.</returns>
    public static XPathNode FirstNamespace(this in XPathNode node, bool includeImplicitXml)
    {
        var row = node.Node.FirstNamespace;
        return row.IsEmpty
            ? (includeImplicitXml ? XPathNode.ImplicitXmlOf(node.Node) : default)
            : XPathNode.NamespaceOf(row, node.Node.Index);
    }

    /// <summary>Gets the next in-scope namespace node of a namespace node.</summary>
    /// <param name="node">The namespace node.</param>
    /// <param name="includeImplicitXml">Whether the implicit <c>xml</c> namespace node counts, as in <see cref="FirstNamespace"/>.</param>
    /// <returns>The namespace node, <see langword="default"/> for none; the implicit <c>xml</c> node comes last.</returns>
    public static XPathNode NextNamespace(this in XPathNode node, bool includeImplicitXml)
    {
        if (node.IsImplicitXml)
        {
            return default;
        }

        var next = node.Node.NextNamespace;
        var element = node.OwnerElement;
        return !next.IsEmpty ? XPathNode.NamespaceOf(next, element)
            : includeImplicitXml && !DeclaresXml(node.Node.Tree!, element)
                ? XPathNode.ImplicitXmlOf(new XmlNode(node.Node.Tree!, element))
            : default;
    }

    // A document may bind the prefix xml itself, to the one namespace name it can have; the node is then a row, and there is no second one.
    private static bool DeclaresXml(XmlTree tree, int element)
    {
        var names = tree.Names;
        for (var row = new XmlNode(tree, element).FirstNamespace; !row.IsEmpty; row = row.NextNamespace)
        {
            var local = row.Name.Local;
            if (!local.IsEmpty && string.Equals(names.GetString(local), ImplicitXmlPrefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the base URI.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The base URI, <see langword="null"/> when there is none.</returns>
    public static Uri? BaseUri(this in XPathNode node) => node.IsImplicitXml ? null : node.Node.BaseUri;

    /// <summary>Gets the string value.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The string value.</returns>
    public static string StringValue(this in XPathNode node) =>
        node.IsImplicitXml ? ImplicitXmlNamespace : node.Node.StringValue;

    /// <summary>Gets the string value of a text, attribute, comment, or processing instruction node without allocating.</summary>
    /// <param name="node">The node.</param>
    /// <param name="value">The characters, empty when no span is available.</param>
    /// <returns><see langword="true"/> when the node is such a leaf of an <see cref="XmlDocumentTree"/>; otherwise use <see cref="StringValue"/>.</returns>
    public static bool TryGetStringValueSpan(this in XPathNode node, out ReadOnlySpan<char> value)
    {
        if (
            node.Node.Tree is XmlDocumentTree tree
            && node.Kind
                is XdmNodeKind.Text
                    or XdmNodeKind.Attribute
                    or XdmNodeKind.Comment
                    or XdmNodeKind.ProcessingInstruction
        )
        {
            value = tree.GetValueSpan(node.Node.Index);
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>Gets the type annotation from a source.</summary>
    /// <param name="node">The node.</param>
    /// <param name="source">The annotation source.</param>
    /// <returns>The annotation.</returns>
    public static XdmTypeId GetTypeAnnotation(this in XPathNode node, IXdmTypeAnnotationSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return source.GetTypeAnnotation(node);
    }

    /// <summary>Gets the typed value with the untyped default: <c>xs:untypedAtomic</c> for documents, elements, attributes, and text, and <c>xs:string</c> for the rest.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The typed value.</returns>
    public static XdmItem TypedValue(this in XPathNode node) => node.TypedValue(UntypedAnnotationSource.Instance);

    /// <summary>Gets the typed value; the source wins where its slot is filled.</summary>
    /// <param name="node">The node.</param>
    /// <param name="source">The annotation source.</param>
    /// <returns>The typed value.</returns>
    public static XdmItem TypedValue(this in XPathNode node, IXdmTypeAnnotationSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (source.TryGetTypedValue(node, out var typed))
        {
            return typed;
        }

        var value = node.StringValue();
        return node.TypeAnnotation == XdmTypeId.XsString ? XdmItem.FromString(value) : XdmItem.FromUntypedAtomic(value);
    }

    private static XPathNode Wrap(XmlNode node) => node.IsEmpty ? default : new XPathNode(node);
}
