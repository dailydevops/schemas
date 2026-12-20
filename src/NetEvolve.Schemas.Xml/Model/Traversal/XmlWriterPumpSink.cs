namespace NetEvolve.Schemas.Xml.Model.Traversal;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Writer;

/// <summary>Forwards the events of the tree pump to a writer, so the pump is compiled for a struct and calls the sealed writer directly.</summary>
internal readonly struct XmlWriterPumpSink(XmlWriter writer) : IXmlSink
{
    public XmlNameTable Names => writer.Names;

    public void StartDocument(in XmlDeclaration declaration) => writer.StartDocument(in declaration);

    public void EndDocument() => writer.EndDocument();

    public void StartElement(XmlName name, XmlPosition position) => writer.StartElement(name, position);

    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => writer.NamespaceDeclaration(prefix, uri);

    public void Attribute(XmlName name, ReadOnlySpan<char> value) => writer.Attribute(name, value);

    public void EndAttributes() => writer.EndAttributes();

    public void EndElement(XmlName name) => writer.EndElement(name);

    public void Text(ReadOnlySpan<char> text, XmlTextKind kind) => writer.Text(text, kind);

    public void Comment(ReadOnlySpan<char> text) => writer.Comment(text);

    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
        writer.ProcessingInstruction(target, data);

    public void Doctype(in XmlDoctypeInfo doctype) => writer.Doctype(in doctype);
}
