namespace NetEvolve.Schemas.Xml.Writer;

using System;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// A struct adapter over <see cref="XmlWriter"/> for the tree pump: a pump over a value type is specialized by the JIT,
/// so the calls into the sealed writer are direct and inlinable instead of interface dispatch through shared generic code.
/// </summary>
/// <remarks>The adapter holds only the reference to the writer, so a copy shares all state.</remarks>
internal readonly struct XmlWriterSink(XmlWriter writer) : IXmlSink
{
    /// <inheritdoc />
    public XmlNameTable Names => writer.Names;

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration) => writer.StartDocument(in declaration);

    /// <inheritdoc />
    public void EndDocument() => writer.EndDocument();

    /// <inheritdoc />
    public void StartElement(XmlName name, XmlPosition position) => writer.StartElement(name, position);

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => writer.NamespaceDeclaration(prefix, uri);

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value) => writer.Attribute(name, value);

    /// <inheritdoc />
    public void EndAttributes() => writer.EndAttributes();

    /// <inheritdoc />
    public void EndElement(XmlName name) => writer.EndElement(name);

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind) => writer.Text(text, kind);

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text) => writer.Comment(text);

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
        writer.ProcessingInstruction(target, data);

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) => writer.Doctype(in doctype);
}
