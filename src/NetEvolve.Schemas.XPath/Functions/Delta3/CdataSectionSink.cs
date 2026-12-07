namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// A sink that writes the text children of the listed elements as CDATA sections (Serialization 3.1, the
/// <c>cdata-section-elements</c> parameter of the xml method); everything else is forwarded unchanged.
/// </summary>
internal sealed class CdataSectionSink : IXmlSink
{
    private readonly IXmlSink _inner;
    private readonly HashSet<string> _elements;
    private readonly List<bool> _open = [];

    /// <summary>Initializes a new instance of the <see cref="CdataSectionSink"/> class.</summary>
    /// <param name="inner">The sink that receives the markup.</param>
    /// <param name="elements">The <c>Q{uri}local</c> keys of the elements.</param>
    public CdataSectionSink(IXmlSink inner, HashSet<string> elements)
    {
        _inner = inner;
        _elements = elements;
    }

    /// <inheritdoc />
    public XmlNameTable Names => _inner.Names;

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration) => _inner.StartDocument(in declaration);

    /// <inheritdoc />
    public void EndDocument() => _inner.EndDocument();

    /// <inheritdoc />
    public void StartElement(XmlName name, XmlPosition position)
    {
        _open.Add(
            _elements.Contains(
                SerializationParameters.NameKey(Names.GetString(name.NamespaceUri), Names.GetString(name.Local))
            )
        );
        _inner.StartElement(name, position);
    }

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => _inner.NamespaceDeclaration(prefix, uri);

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value) => _inner.Attribute(name, value);

    /// <inheritdoc />
    public void EndAttributes() => _inner.EndAttributes();

    /// <inheritdoc />
    public void EndElement(XmlName name)
    {
        _open.RemoveAt(_open.Count - 1);
        _inner.EndElement(name);
    }

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind) =>
        _inner.Text(text, _open.Count > 0 && _open[_open.Count - 1] ? XmlTextKind.CData : kind);

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text) => _inner.Comment(text);

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
        _inner.ProcessingInstruction(target, data);

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) => _inner.Doctype(in doctype);
}
