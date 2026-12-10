namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// A sink that masks the mapped characters of text and attribute values with placeholders (Serialization 3.1, the
/// <c>use-character-maps</c> parameter of the xml method); <see cref="CharacterMap.Restore"/> turns the placeholders of the written
/// markup into the replacement strings, which are output as they are, without escaping. Everything else is forwarded unchanged.
/// </summary>
internal sealed class CharacterMapSink : IXmlSink
{
    private readonly IXmlSink _inner;
    private readonly CharacterMap _map;

    /// <summary>Initializes a new instance of the <see cref="CharacterMapSink"/> class.</summary>
    /// <param name="inner">The sink that receives the markup.</param>
    /// <param name="map">The character map.</param>
    public CharacterMapSink(IXmlSink inner, CharacterMap map)
    {
        _inner = inner;
        _map = map;
    }

    /// <inheritdoc />
    public XmlNameTable Names => _inner.Names;

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration) => _inner.StartDocument(in declaration);

    /// <inheritdoc />
    public void EndDocument() => _inner.EndDocument();

    /// <inheritdoc />
    public void StartElement(XmlName name, XmlPosition position) => _inner.StartElement(name, position);

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => _inner.NamespaceDeclaration(prefix, uri);

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value) =>
        _inner.Attribute(name, _map.Mask(value.ToString()).AsSpan());

    /// <inheritdoc />
    public void EndAttributes() => _inner.EndAttributes();

    /// <inheritdoc />
    public void EndElement(XmlName name) => _inner.EndElement(name);

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind) =>
        _inner.Text(kind == XmlTextKind.CData ? text : _map.Mask(text.ToString()).AsSpan(), kind);

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text) => _inner.Comment(text);

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
        _inner.ProcessingInstruction(target, data);

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) => _inner.Doctype(in doctype);
}
