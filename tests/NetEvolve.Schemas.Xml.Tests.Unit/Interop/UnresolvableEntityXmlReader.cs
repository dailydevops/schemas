namespace NetEvolve.Schemas.Xml.Tests.Unit.Interop;

using System.Xml;

/// <summary>A reader that reports one entity reference node it cannot resolve.</summary>
internal sealed class UnresolvableEntityXmlReader : XmlReader
{
    private readonly XmlReader _inner;
    private bool _delivered;

    internal UnresolvableEntityXmlReader(XmlReader inner) => _inner = inner;

    public override XmlNodeType NodeType => _delivered && _atReference ? XmlNodeType.EntityReference : _inner.NodeType;

    private bool _atReference;

    public override bool CanResolveEntity => false;

    public override string Name => _atReference ? "e" : _inner.Name;

    public override string LocalName => _inner.LocalName;

    public override string NamespaceURI => _inner.NamespaceURI;

    public override string Prefix => _inner.Prefix;

    public override bool HasValue => _inner.HasValue;

    public override string Value => _atReference ? string.Empty : _inner.Value;

    public override int Depth => _inner.Depth;

    public override string BaseURI => _inner.BaseURI;

    public override bool IsEmptyElement => !_atReference && _inner.IsEmptyElement;

    public override int AttributeCount => _atReference ? 0 : _inner.AttributeCount;

    public override bool EOF => _inner.EOF;

    public override ReadState ReadState => _inner.ReadState;

    public override XmlNameTable NameTable => _inner.NameTable;

    public override string? GetAttribute(string name) => _inner.GetAttribute(name);

    public override string? GetAttribute(string name, string? namespaceURI) => _inner.GetAttribute(name, namespaceURI);

    public override string GetAttribute(int i) => _inner.GetAttribute(i);

    public override string? LookupNamespace(string prefix) => _inner.LookupNamespace(prefix);

    public override bool MoveToAttribute(string name) => _inner.MoveToAttribute(name);

    public override bool MoveToAttribute(string name, string? ns) => _inner.MoveToAttribute(name, ns);

    public override bool MoveToFirstAttribute() => _inner.MoveToFirstAttribute();

    public override bool MoveToNextAttribute() => _inner.MoveToNextAttribute();

    public override bool MoveToElement() => _inner.MoveToElement();

    public override bool ReadAttributeValue() => _inner.ReadAttributeValue();

    public override void ResolveEntity() => throw new System.InvalidOperationException();

    public override bool Read()
    {
        _atReference = false;
        if (!_inner.Read())
        {
            return false;
        }

        // The text node of the sample becomes the reference node.
        if (!_delivered && _inner.NodeType == XmlNodeType.Text)
        {
            _delivered = true;
            _atReference = true;
        }

        return true;
    }
}
