namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>
/// The sink of the xhtml serialization method (Serialization 3.1, 7): markup like the xml method, except that an element in the
/// XHTML namespace without content is written as <c>&lt;br /&gt;</c> when the HTML element is declared empty and as
/// <c>&lt;p&gt;&lt;/p&gt;</c> otherwise.
/// </summary>
internal sealed class XhtmlSerializationSink : IXmlSink
{
    private const string XhtmlNamespace = "http://www.w3.org/1999/xhtml";

    // The elements that HTML 4.01, XHTML 1.0 and HTML 5 declare empty.
    private static readonly string[] VoidElements =
    [
        "area",
        "base",
        "basefont",
        "br",
        "col",
        "embed",
        "frame",
        "hr",
        "img",
        "input",
        "isindex",
        "link",
        "meta",
        "param",
        "source",
        "track",
        "wbr",
    ];

    private readonly StringBuilder _output = new();
    private bool _tagOpen;

    /// <summary>Initializes a new instance of the <see cref="XhtmlSerializationSink"/> class.</summary>
    /// <param name="names">The name table of the sink.</param>
    public XhtmlSerializationSink(XmlNameTable names) => Names = names;

    /// <inheritdoc />
    public XmlNameTable Names { get; }

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration) { }

    /// <inheritdoc />
    public void EndDocument() { }

    /// <inheritdoc />
    public void StartElement(XmlName name, XmlPosition position)
    {
        CloseTag();
        _ = _output.Append('<');
        AppendName(name);
    }

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
    {
        var declared = Names.GetString(prefix);
        _ = _output.Append(" xmlns");
        if (declared.Length > 0)
        {
            _ = _output.Append(':').Append(declared);
        }

        _ = _output.Append("=\"");
        AppendEscaped(Names.GetString(uri).AsSpan(), attribute: true);
        _ = _output.Append('"');
    }

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value)
    {
        _ = _output.Append(' ');
        AppendName(name);
        _ = _output.Append("=\"");
        AppendEscaped(value, attribute: true);
        _ = _output.Append('"');
    }

    /// <inheritdoc />
    public void EndAttributes() => _tagOpen = true;

    /// <inheritdoc />
    public void EndElement(XmlName name)
    {
        if (_tagOpen)
        {
            _tagOpen = false;
            if (!IsXhtml(name))
            {
                _ = _output.Append("/>");
            }
            else if (Array.IndexOf(VoidElements, Names.GetString(name.Local)) >= 0)
            {
                _ = _output.Append(" />");
            }
            else
            {
                _ = _output.Append("></");
                AppendName(name);
                _ = _output.Append('>');
            }

            return;
        }

        _ = _output.Append("</");
        AppendName(name);
        _ = _output.Append('>');
    }

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind)
    {
        if (text.IsEmpty)
        {
            return;
        }

        CloseTag();
        AppendEscaped(text, attribute: false);
    }

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text)
    {
        CloseTag();
        _ = _output.Append("<!--");
        AppendRaw(text);
        _ = _output.Append("-->");
    }

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data)
    {
        CloseTag();
        _ = _output.Append("<?").Append(Names.GetString(target));
        if (!data.IsEmpty)
        {
            _ = _output.Append(' ');
            AppendRaw(data);
        }

        _ = _output.Append("?>");
    }

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) { }

    /// <inheritdoc />
    public override string ToString() => _output.ToString();

    private bool IsXhtml(XmlName name) =>
        string.Equals(Names.GetString(name.NamespaceUri), XhtmlNamespace, StringComparison.Ordinal);

    private void CloseTag()
    {
        if (_tagOpen)
        {
            _tagOpen = false;
            _ = _output.Append('>');
        }
    }

    private void AppendName(XmlName name)
    {
        var prefix = Names.GetString(name.Prefix);
        if (prefix.Length > 0)
        {
            _ = _output.Append(prefix).Append(':');
        }

        _ = _output.Append(Names.GetString(name.Local));
    }

    // StringBuilder takes no span on netstandard2.0.
    private void AppendRaw(ReadOnlySpan<char> value)
    {
        foreach (var c in value)
        {
            _ = _output.Append(c);
        }
    }

    private void AppendEscaped(ReadOnlySpan<char> value, bool attribute)
    {
        foreach (var c in value)
        {
            _ = c switch
            {
                '&' => _output.Append("&amp;"),
                '<' => _output.Append("&lt;"),
                '>' when !attribute => _output.Append("&gt;"),
                '"' when attribute => _output.Append("&quot;"),
                '\t' when attribute => _output.Append("&#9;"),
                '\n' when attribute => _output.Append("&#10;"),
                '\r' => _output.Append("&#13;"),
                _ => _output.Append(c),
            };
        }
    }
}
