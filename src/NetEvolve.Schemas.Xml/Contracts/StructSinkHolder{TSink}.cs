namespace NetEvolve.Schemas.Xml.Contracts;

using System;
using NetEvolve.Schemas.Xml.Dtd.Contracts;

/// <summary>The heap home of a wrapped struct sink; the reader reaches the info event through its interface.</summary>
internal sealed class StructSinkHolder<TSink>(TSink sink) : IXmlAttributeInfoSink
    where TSink : struct, IXmlAttributeInfoSink
{
    internal TSink Sink = sink;

    public XmlNameTable Names => Sink.Names;

    public void StartDocument(in XmlDeclaration declaration) => Sink.StartDocument(in declaration);

    public void EndDocument() => Sink.EndDocument();

    public void StartElement(XmlName name, XmlPosition position) => Sink.StartElement(name, position);

    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => Sink.NamespaceDeclaration(prefix, uri);

    public void Attribute(XmlName name, ReadOnlySpan<char> value) => Sink.Attribute(name, value);

    public void AttributeInfo(in ValidationAttributeInfo attribute) => Sink.AttributeInfo(in attribute);

    public void EndAttributes() => Sink.EndAttributes();

    public void EndElement(XmlName name) => Sink.EndElement(name);

    public void Text(ReadOnlySpan<char> text, XmlTextKind kind) => Sink.Text(text, kind);

    public void Comment(ReadOnlySpan<char> text) => Sink.Comment(text);

    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
        Sink.ProcessingInstruction(target, data);

    public void Doctype(in XmlDoctypeInfo doctype) => Sink.Doctype(in doctype);
}
