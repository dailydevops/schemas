namespace NetEvolve.Schemas.XPath.Interop;

using System.Collections.Generic;
using System.Xml.XPath;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using XmlNode = NetEvolve.Schemas.Xml.Contracts.XmlNode;

/// <summary>The snapshot that <see cref="XPathNavigatorInterop.Import"/> made of an <see cref="XPathNavigator"/>.</summary>
/// <remarks>The nodes are those of the snapshot, never the nodes of the source; later changes of the source are invisible.</remarks>
public sealed class XPathNavigatorImport
{
    private readonly Dictionary<XmlNode, XPathNavigator>? _sources;

    internal XPathNavigatorImport(XmlTree tree, Dictionary<XmlNode, XPathNavigator>? sources)
    {
        Tree = tree;
        _sources = sources;
    }

    /// <summary>Gets the tree of the snapshot.</summary>
    public XmlTree Tree { get; }

    /// <summary>Gets the document node of the snapshot.</summary>
    public XPathNode Root => new(Tree.Document);

    /// <summary>Gets the source position of a node of the snapshot.</summary>
    /// <param name="node">A node of the snapshot.</param>
    /// <param name="source">A new navigator on the source node; a merged text node gives the first of the merged source nodes.</param>
    /// <returns>
    /// <see langword="false"/> without <see cref="XPathNavigatorImportOptions.KeepSourceMap"/>, for a node of another tree, for a
    /// namespace node, and for the document node of a snapshot of an element.
    /// </returns>
    public bool TryGetSourceNavigator(in XPathNode node, out XPathNavigator? source)
    {
        source = _sources is not null && _sources.TryGetValue(node.Node, out var found) ? found.Clone() : null;
        return source is not null;
    }
}
