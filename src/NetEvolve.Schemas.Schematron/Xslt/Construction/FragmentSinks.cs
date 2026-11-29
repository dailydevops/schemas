namespace NetEvolve.Schemas.Schematron.Xslt.Construction;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Begins and ends a temporary tree whose node is parentless, with a fallback for a sink that has no such tree.</summary>
internal static class FragmentSinks
{
    /// <summary>Begins a temporary tree whose node is parentless; a sink that cannot return one gives a tree with a document node.</summary>
    /// <param name="sink">The item sink.</param>
    /// <returns>The events of the tree.</returns>
    internal static IXmlSink Begin(ISequenceSink sink) =>
        sink is IFragmentSink fragments ? fragments.BeginFragment() : sink.BeginTree();

    /// <summary>Ends a tree of <see cref="Begin"/>.</summary>
    /// <param name="sink">The item sink.</param>
    /// <param name="tree">The tree.</param>
    /// <returns>The node that the tree holds: parentless, or the first child of the document node for a sink without fragments.</returns>
    internal static XdmItem End(ISequenceSink sink, IXmlSink tree)
    {
        if (sink is IFragmentSink fragments)
        {
            return fragments.EndFragment(tree);
        }

        _ = sink.EndTree(tree).TryGetNode(out var node);
        return XdmItem.FromNode(new XPathNode(node.Node.FirstChild));
    }
}
