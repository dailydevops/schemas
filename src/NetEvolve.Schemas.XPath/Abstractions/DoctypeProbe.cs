namespace NetEvolve.Schemas.XPath.Abstractions;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>Finds out whether a document has a document type declaration: the tree of the XDM keeps none, and a validating load needs one.</summary>
internal sealed class DoctypeProbe : IXmlDoctypeDeclarationsSink
{
    private readonly SpanInterningNameTable _names = new(XmlReaderLimits.Default.MaxDistinctNames);

    private DoctypeProbe() { }

    /// <inheritdoc />
    public XmlNameTable Names => _names;

    private bool Found { get; set; }

    private IDtdDeclarations? Declarations { get; set; }

    /// <summary>Reads a document and reports its document type declaration.</summary>
    /// <param name="content">The encoded document.</param>
    /// <param name="options">The reader options; DTD processing has to be on.</param>
    /// <returns><see langword="true"/> when the document has a document type declaration.</returns>
    internal static bool HasDoctype(ReadOnlySpan<byte> content, XmlReaderOptions options)
    {
        using var reader = XmlPipelineReader.Create(content, options);
        var probe = new DoctypeProbe();
        var sink = probe;
        _ = reader.Pump(ref sink);
        return probe.Found;
    }

    /// <summary>Reads a document and reports the declarations of its document type declaration.</summary>
    /// <param name="content">The encoded document.</param>
    /// <param name="options">The reader options; DTD processing has to be on.</param>
    /// <returns>The declarations, <see langword="null"/> when the document has no document type declaration.</returns>
    internal static IDtdDeclarations? ReadDeclarations(ReadOnlySpan<byte> content, XmlReaderOptions options)
    {
        using var reader = XmlPipelineReader.Create(content, options);
        var probe = new DoctypeProbe();
        var sink = probe;
        _ = reader.Pump(ref sink);
        return probe.Declarations;
    }

    /// <summary>Reads a document of characters and reports the declarations of its document type declaration.</summary>
    /// <param name="content">The document.</param>
    /// <param name="options">The reader options; DTD processing has to be on.</param>
    /// <returns>The declarations, <see langword="null"/> when the document has no document type declaration.</returns>
    internal static IDtdDeclarations? ReadDeclarations(ReadOnlyMemory<char> content, XmlReaderOptions options)
    {
        using var reader = XmlPipelineReader.CreateFromMemory(content, options);
        var probe = new DoctypeProbe();
        var sink = probe;
        _ = reader.Pump(ref sink);
        return probe.Declarations;
    }

    /// <summary>Reads a document of characters and reports its document type declaration.</summary>
    /// <param name="content">The document.</param>
    /// <param name="options">The reader options; DTD processing has to be on.</param>
    /// <returns><see langword="true"/> when the document has a document type declaration.</returns>
    internal static bool HasDoctype(ReadOnlyMemory<char> content, XmlReaderOptions options)
    {
        using var reader = XmlPipelineReader.CreateFromMemory(content, options);
        var probe = new DoctypeProbe();
        var sink = probe;
        _ = reader.Pump(ref sink);
        return probe.Found;
    }

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) => Found = true;

    /// <inheritdoc />
    public void DoctypeDeclarations(IDtdDeclarations declarations) => Declarations = declarations;

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration) { }

    /// <inheritdoc />
    public void EndDocument() { }

    /// <inheritdoc />
    public void StartElement(XmlName name, XmlPosition position) { }

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) { }

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value) { }

    /// <inheritdoc />
    public void EndAttributes() { }

    /// <inheritdoc />
    public void EndElement(XmlName name) { }

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind) { }

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text) { }

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) { }
}
