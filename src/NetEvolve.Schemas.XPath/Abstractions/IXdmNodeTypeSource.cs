namespace NetEvolve.Schemas.XPath.Abstractions;

using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>A typed document that also names the complex type of an element; <see cref="IXPathTypedDocument"/> implements it optionally.</summary>
internal interface IXdmNodeTypeSource
{
    /// <summary>Looks up the complex type that assessed an element.</summary>
    /// <param name="node">The node.</param>
    /// <param name="view">The type; <see langword="null"/> for an attribute, an element of a simple type, and a node the document did not validate.</param>
    /// <returns><see langword="true"/> when the element was assessed against a complex type.</returns>
    bool TryGetComplexType(in XPathNode node, out IXdmComplexTypeView? view);
}
