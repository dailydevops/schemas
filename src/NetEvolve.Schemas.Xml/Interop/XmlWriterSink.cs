namespace NetEvolve.Schemas.Xml.Interop;

using System;
using System.Xml;
using NetEvolve.Schemas.Xml.Contracts;
using XmlDeclaration = NetEvolve.Schemas.Xml.Contracts.XmlDeclaration;
using XmlNameTable = NetEvolve.Schemas.Xml.Contracts.XmlNameTable;

/// <summary>An <see cref="IXmlSink"/> that forwards the events to a <see cref="XmlWriter"/> of the base class library.</summary>
/// <remarks>
/// <para>
/// Pump a reader or a node of the document model (<see cref="NetEvolve.Schemas.Xml.Model.Traversal.XmlTreePump"/>) into the sink; the
/// sink owns no tree walk of its own. The sink does not close or dispose the writer, and it flushes the writer when the document ends.
/// </para>
/// <para>
/// Mapping: the sink starts the document of the writer (<c>WriteStartDocument</c>) only when the source has an XML declaration, passing its
/// <c>standalone</c> value; whether and how the declaration is written, and its encoding, follow the settings of the writer. Namespace declarations become <c>xmlns</c> attributes before the attributes of the element; a prefix that is
/// declared with an empty URI is skipped, because XML 1.0 cannot undeclare a prefix. Text of kind <see cref="XmlTextKind.CData"/> is
/// written as a CDATA section, every other kind as escaped character data; consecutive CDATA events give consecutive sections. The
/// document type declaration is written with its name, identifiers, and internal subset. Positions are ignored. An entity reference
/// is written as <c>&amp;name;</c> (<c>WriteEntityRef</c>) and its expansion events are not written, so the reference is not duplicated.
/// </para>
/// <para>Limitation: the rules of the writer apply, so an event order or a name that the writer rejects throws its <see cref="InvalidOperationException"/> or <see cref="ArgumentException"/>.</para>
/// </remarks>
public sealed class XmlWriterSink : IXmlEntityReferenceSink
{
    private const string XmlnsUri = "http://www.w3.org/2000/xmlns/";

    private readonly XmlWriter _writer;
    private bool _documentStarted;
    private int _inReference;

    /// <summary>Initializes a new instance of the <see cref="XmlWriterSink"/> class.</summary>
    /// <param name="writer">The writer that receives the events; the caller owns it.</param>
    /// <param name="names">The table that resolves and issues the symbols of the events: the table of the tree that is pumped, or the one the reader interns into.</param>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> or <paramref name="names"/> is <see langword="null"/>.</exception>
    public XmlWriterSink(XmlWriter writer, XmlNameTable names)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(names);

        _writer = writer;
        Names = names;
    }

    /// <inheritdoc />
    public XmlNameTable Names { get; }

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration)
    {
        if (declaration.Version.IsEmpty)
        {
            return;
        }

        _documentStarted = true;
        if (declaration.Standalone is { } standalone)
        {
            _writer.WriteStartDocument(standalone);
        }
        else
        {
            _writer.WriteStartDocument();
        }
    }

    /// <inheritdoc />
    public void EndDocument()
    {
        if (_documentStarted)
        {
            _writer.WriteEndDocument();
        }

        _writer.Flush();
    }

    /// <inheritdoc />
    public void StartElement(XmlName name, XmlPosition position)
    {
        if (_inReference == 0)
        {
            _writer.WriteStartElement(
                Names.GetString(name.Prefix),
                Names.GetString(name.Local),
                Names.GetString(name.NamespaceUri)
            );
        }
    }

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
    {
        if (_inReference != 0)
        {
            return;
        }

        var prefixText = Names.GetString(prefix);
        var uriText = Names.GetString(uri);
        if (prefixText.Length == 0)
        {
            _writer.WriteAttributeString(string.Empty, "xmlns", XmlnsUri, uriText);
        }
        else if (uriText.Length != 0)
        {
            _writer.WriteAttributeString("xmlns", prefixText, XmlnsUri, uriText);
        }
    }

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value)
    {
        if (_inReference == 0)
        {
            _writer.WriteAttributeString(
                Names.GetString(name.Prefix),
                Names.GetString(name.Local),
                Names.GetString(name.NamespaceUri),
                value.ToString()
            );
        }
    }

    /// <inheritdoc />
    public void EndAttributes() { }

    /// <inheritdoc />
    public void EndElement(XmlName name)
    {
        if (_inReference == 0)
        {
            _writer.WriteEndElement();
        }
    }

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind)
    {
        if (_inReference != 0)
        {
            return;
        }

        if (kind == XmlTextKind.CData)
        {
            _writer.WriteCData(text.ToString());
        }
        else
        {
            _writer.WriteString(text.ToString());
        }
    }

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text)
    {
        if (_inReference == 0)
        {
            _writer.WriteComment(text.ToString());
        }
    }

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data)
    {
        if (_inReference == 0)
        {
            _writer.WriteProcessingInstruction(Names.GetString(target), data.ToString());
        }
    }

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) =>
        _writer.WriteDocType(
            doctype.Name.ToString(),
            doctype.PublicId.IsEmpty ? null : doctype.PublicId.ToString(),
            doctype.SystemId.IsEmpty ? null : doctype.SystemId.ToString(),
            doctype.InternalSubset.IsEmpty ? null : doctype.InternalSubset.ToString()
        );

    /// <inheritdoc />
    public void StartEntityReference(XmlSymbol name)
    {
        if (_inReference++ == 0)
        {
            _writer.WriteEntityRef(Names.GetString(name));
        }
    }

    /// <inheritdoc />
    public void EndEntityReference(XmlSymbol name) => _inReference--;
}
