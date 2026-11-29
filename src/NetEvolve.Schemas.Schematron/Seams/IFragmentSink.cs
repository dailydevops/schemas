namespace NetEvolve.Schemas.Schematron.Seams;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A sequence sink that can return a constructed node without a parent: the node is the root of its own tree
/// (XSLT 2.0 section 5.7.1), which a temporary tree with a document node cannot express.
/// </summary>
internal interface IFragmentSink : ISequenceSink
{
    /// <summary>Begins a temporary tree without a document node.</summary>
    IXmlSink BeginFragment();

    /// <summary>Completes a temporary tree of <see cref="BeginFragment"/> and returns its only top-level node as an item.</summary>
    XdmItem EndFragment(IXmlSink tree);
}
