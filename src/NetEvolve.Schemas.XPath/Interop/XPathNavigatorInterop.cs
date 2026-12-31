namespace NetEvolve.Schemas.XPath.Interop;

using System;
using System.Threading;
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
    /// <returns>The navigator; its root is the document node of the tree of <paramref name="node"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="default"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="node"/> is a document type or entity reference node, which the data model does not have.</exception>
    public static XPathNavigator CreateNavigator(this XPathNode node)
    {
        ArgumentNullException.ThrowIfNull(node.Tree, nameof(node));

        return XPathTreeNavigator.Create(node.Node, null);
    }

    /// <summary>Creates a navigator positioned at the document node of a tree.</summary>
    /// <param name="tree">The tree.</param>
    /// <returns>The navigator.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tree"/> is <see langword="null"/>.</exception>
    public static XPathNavigator CreateNavigator(this XmlTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        return XPathTreeNavigator.Create(tree.Document, null);
    }

    /// <summary>Creates a navigator positioned at a node, with options.</summary>
    /// <param name="node">The node: a document, element, attribute, namespace, text, comment, or processing instruction node.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XPathNavigatorOptions.Default"/>: an untyped navigator.</param>
    /// <returns>The navigator; its root is the document node of the tree of <paramref name="node"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="default"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="node"/> is a document type or entity reference node, which the data model does not have.</exception>
    public static XPathNavigator CreateNavigator(this XPathNode node, XPathNavigatorOptions? options)
    {
        ArgumentNullException.ThrowIfNull(node.Tree, nameof(node));

        return XPathTreeNavigator.Create(node.Node, options?.TypedDocument);
    }

    /// <summary>Creates a navigator positioned at the document node of a tree, with options.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XPathNavigatorOptions.Default"/>: an untyped navigator.</param>
    /// <returns>The navigator.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tree"/> is <see langword="null"/>.</exception>
    public static XPathNavigator CreateNavigator(this XmlTree tree, XPathNavigatorOptions? options)
    {
        ArgumentNullException.ThrowIfNull(tree);

        return XPathTreeNavigator.Create(tree.Document, options?.TypedDocument);
    }

    /// <summary>Copies the document or the element under a navigator into a tree of this library.</summary>
    /// <param name="source">A navigator on a root or an element node; it is not moved.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XPathNavigatorImportOptions.Default"/>.</param>
    /// <param name="cancellationToken">Cancels the copy.</param>
    /// <returns>The snapshot.</returns>
    /// <remarks>
    /// The snapshot is untyped: <c>SchemaInfo</c> is not read. An element gives a new document with that element, which keeps
    /// every namespace binding in scope. The base URI of the navigator becomes the document URI. There is no DTD, so no ID attributes.
    /// Evaluate over <see cref="XPathNavigatorImport.Root"/> like over a parsed document.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="source"/> is on another kind of node.</exception>
    /// <exception cref="XmlParseException">The source exceeds the depth limit (<c>XML1102</c>) or the node limit (<c>XML1108</c>).</exception>
    /// <exception cref="OperationCanceledException">The token is cancelled.</exception>
    public static XPathNavigatorImport Import(
        XPathNavigator source,
        XPathNavigatorImportOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);

        return NavigatorImporter.Import(source, options ?? XPathNavigatorImportOptions.Default, cancellationToken);
    }
}
