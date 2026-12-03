namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>An annotation source that types the elements by their local name, the way a schema gives them a type.</summary>
internal sealed class IdAnnotations : IXdmTypeAnnotationSource
{
    private readonly Dictionary<string, XdmTypeId> _types;

    internal IdAnnotations(params (string Local, string Type)[] types)
    {
        _types = [];
        foreach (var (local, type) in types)
        {
            _types[local] = XdmTypes.Get(type);
        }
    }

    public XdmTypeId GetTypeAnnotation(in XPathNode node) =>
        node.Node.Kind == Xml.Contracts.XmlNodeKind.Element
        && _types.TryGetValue(node.Tree!.Names.GetString(node.Node.Name.Local), out var type)
            ? type
            : node.TypeAnnotation;

    public bool TryGetTypedValue(in XPathNode node, out XdmItem typedValue)
    {
        typedValue = default;
        return false;
    }

    public bool TryGetTypedValues(in XPathNode node, out XdmSequence values)
    {
        values = XdmSequence.Empty;
        return false;
    }

    public bool HasTypedValue(in XPathNode node) => true;

    public bool IsNilled(in XPathNode node) => false;
}
