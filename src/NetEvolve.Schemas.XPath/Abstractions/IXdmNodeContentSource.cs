namespace NetEvolve.Schemas.XPath.Abstractions;

using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>A typed document that also describes the type of an element or attribute; <see cref="IXPathTypedDocument"/> implements it optionally.</summary>
/// <remarks>
/// Internal on purpose, like <see cref="IXdmNodeTypeSource"/>: the public <see cref="IXPathTypedDocument"/> exposes no content model, and a host that
/// implements it keeps its behavior. A typed document that implements this interface opts in to the schema-determined layout of
/// <c>fn:element-to-map</c>.
/// </remarks>
internal interface IXdmNodeContentSource
{
    /// <summary>Describes the type that assessed a node.</summary>
    /// <param name="node">The element or attribute.</param>
    /// <param name="info">The description; <see langword="null"/> when the node was not validated or has the type <c>xs:anyType</c>, <c>xs:anySimpleType</c>, or an untyped one.</param>
    /// <returns><see langword="true"/> when the node was assessed against a type that the function treats as typed.</returns>
    bool TryGetContent(in XPathNode node, out XdmContentInfo? info);
}
