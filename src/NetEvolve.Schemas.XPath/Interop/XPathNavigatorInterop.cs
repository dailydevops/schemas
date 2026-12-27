namespace NetEvolve.Schemas.XPath.Interop;

using System;
using System.Xml.XPath;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>Exposes the library tree as a <see cref="XPathNavigator"/>, for the System.Xml APIs that take one.</summary>
/// <remarks>
/// <para>
/// The navigator is a read-only view over the immutable tree: it copies nothing. Evaluation does not go through it: a navigator
/// runs the base class library's XPath 1.0 engine (<see cref="XPathNavigator.Select(string)"/>, XSLT), without the limits, work budget,
/// cancellation, or resolver policy of this library. To evaluate with this library, compile an expression and evaluate it over the node;
/// see <see cref="XPathTreeNavigator"/> for the mapping.
/// </para>
/// <para>The methods are classic extension methods: the package avoids C# 14 extension members.</para>
/// </remarks>
public static class XPathNavigatorInterop
{
    /// <summary>Creates a navigator positioned at a node.</summary>
    /// <param name="node">The node: a document, element, attribute, namespace, text, comment, or processing instruction node.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XPathNavigatorOptions.Default"/>: an untyped navigator.</param>
    /// <returns>The navigator; its root is the document node of the tree of <paramref name="node"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="default"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="node"/> is a document type or entity reference node, which the data model does not have.</exception>
    public static XPathNavigator CreateNavigator(this XPathNode node, XPathNavigatorOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(node.Tree, nameof(node));

        return XPathTreeNavigator.Create(node.Node, options?.TypedDocument);
    }

    /// <summary>Creates a navigator positioned at the document node of a tree.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XPathNavigatorOptions.Default"/>: an untyped navigator.</param>
    /// <returns>The navigator.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tree"/> is <see langword="null"/>.</exception>
    public static XPathNavigator CreateNavigator(this XmlTree tree, XPathNavigatorOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(tree);

        return XPathTreeNavigator.Create(tree.Document, options?.TypedDocument);
    }
}
