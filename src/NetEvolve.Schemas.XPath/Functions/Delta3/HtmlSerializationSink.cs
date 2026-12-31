namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>
/// The sink of the html serialization method (Serialization 3.1, 7, HTML 5): an element in no namespace or in the XHTML namespace
/// is an HTML element, written without a prefix and never self-closed; a void element has no end tag, the content of
/// <c>script</c> and <c>style</c> is not escaped, a boolean attribute whose value equals its name is minimized, and a processing
/// instruction ends with <c>&gt;</c> (HTML 5 under Serialization 4.0 writes it as a comment instead). No XML declaration is written.
/// </summary>
internal sealed class HtmlSerializationSink : IXmlSink
{
    private const string XhtmlNamespace = "http://www.w3.org/1999/xhtml";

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
        "keygen",
        "link",
        "meta",
        "param",
        "source",
        "track",
        "wbr",
    ];

    private static readonly string[] BooleanAttributes =
    [
        "allowfullscreen",
        "async",
        "autofocus",
        "autoplay",
        "checked",
        "compact",
        "controls",
        "declare",
        "default",
        "defer",
        "disabled",
        "formnovalidate",
        "hidden",
        "ismap",
        "itemscope",
        "loop",
        "multiple",
        "muted",
        "nohref",
        "nomodule",
        "noresize",
        "noshade",
        "novalidate",
        "nowrap",
        "open",
        "readonly",
        "required",
        "reversed",
        "selected",
    ];

    private readonly StringBuilder _output = new();
    private bool _tagOpen;
    private bool _htmlElement;
    private int _rawDepth;

    private readonly bool _instructionsAsComments;

    /// <summary>Initializes a new instance of the <see cref="HtmlSerializationSink"/> class.</summary>
    /// <param name="names">The name table of the sink.</param>
    /// <param name="instructionsAsComments">
    /// <see langword="true"/> for HTML 5 under Serialization 4.0, which writes a processing instruction as a comment.
    /// </param>
    public HtmlSerializationSink(XmlNameTable names, bool instructionsAsComments = false)
    {
        Names = names;
        _instructionsAsComments = instructionsAsComments;
    }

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
        _htmlElement = IsHtml(name);
        _ = _output.Append('<');
        AppendName(name, _htmlElement);
        if (_htmlElement && _rawDepth == 0 && IsRawText(name))
        {
            _rawDepth = 1;
        }
        else if (_rawDepth > 0)
        {
            _rawDepth++;
        }
    }

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
    {
        var declared = Names.GetString(uri);
        if (string.Equals(declared, XhtmlNamespace, StringComparison.Ordinal))
        {
            return;
        }

        var local = Names.GetString(prefix);
        _ = _output.Append(" xmlns");
        if (local.Length > 0)
        {
            _ = _output.Append(':').Append(local);
        }

        _ = _output.Append("=\"");
        AppendEscaped(declared.AsSpan(), attribute: true);
        _ = _output.Append('"');
    }

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value)
    {
        _ = _output.Append(' ');
        AppendName(name, htmlElement: false);
        if (_htmlElement && IsBoolean(name, value))
        {
            return;
        }

        _ = _output.Append("=\"");
        AppendEscaped(value, attribute: true);
        _ = _output.Append('"');
    }

    /// <inheritdoc />
    public void EndAttributes() => _tagOpen = true;

    /// <inheritdoc />
    public void EndElement(XmlName name)
    {
        var html = IsHtml(name);
        if (_rawDepth > 0)
        {
            _rawDepth--;
        }

        if (_tagOpen)
        {
            _tagOpen = false;
            _ = _output.Append('>');
        }

        if (html && Contains(VoidElements, Names.GetString(name.Local)))
        {
            return;
        }

        _ = _output.Append("</");
        AppendName(name, html);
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
        if (_rawDepth > 0)
        {
            AppendRaw(text);
        }
        else
        {
            AppendEscaped(text, attribute: false);
        }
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
        if (_instructionsAsComments)
        {
            _ = _output.Append("<!--?");
            AppendSeparated(Names.GetString(target).AsSpan());
            if (!data.IsEmpty)
            {
                _ = _output.Append(' ');
                AppendSeparated(data);
            }

            _ = _output.Append("?-->");
            return;
        }

        _ = _output.Append("<?").Append(Names.GetString(target));
        if (!data.IsEmpty)
        {
            _ = _output.Append(' ');
            AppendRaw(data);
        }

        _ = _output.Append('>');
    }

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) { }

    /// <inheritdoc />
    public override string ToString() => _output.ToString();

    private bool IsHtml(XmlName name)
    {
        var uri = Names.GetString(name.NamespaceUri);
        return uri.Length == 0 || string.Equals(uri, XhtmlNamespace, StringComparison.Ordinal);
    }

    private static bool Contains(string[] set, string local)
    {
        foreach (var candidate in set)
        {
            if (string.Equals(candidate, local, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsRawText(XmlName name)
    {
        var local = Names.GetString(name.Local);
        return string.Equals(local, "script", StringComparison.OrdinalIgnoreCase)
            || string.Equals(local, "style", StringComparison.OrdinalIgnoreCase);
    }

    private bool IsBoolean(XmlName name, ReadOnlySpan<char> value) =>
        Names.GetString(name.NamespaceUri).Length == 0
        && Names.GetString(name.Prefix).Length == 0
        && Contains(BooleanAttributes, Names.GetString(name.Local))
        && value.Equals(Names.GetString(name.Local).AsSpan(), StringComparison.OrdinalIgnoreCase);

    private void CloseTag()
    {
        if (_tagOpen)
        {
            _tagOpen = false;
            _ = _output.Append('>');
        }
    }

    private void AppendName(XmlName name, bool htmlElement)
    {
        if (!htmlElement)
        {
            var prefix = Names.GetString(name.Prefix);
            if (prefix.Length > 0)
            {
                _ = _output.Append(prefix).Append(':');
            }
        }

        _ = _output.Append(Names.GetString(name.Local));
    }

    // Two adjacent hyphens are separated by a space, so the content cannot end the comment.
    private void AppendSeparated(ReadOnlySpan<char> value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            if (i > 0 && value[i] == '-' && value[i - 1] == '-')
            {
                _ = _output.Append(' ');
            }

            _ = _output.Append(value[i]);
        }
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
                '<' when !attribute => _output.Append("&lt;"),
                '>' when !attribute => _output.Append("&gt;"),
                '"' when attribute => _output.Append("&quot;"),
                '\r' => _output.Append("&#13;"),
                _ => _output.Append(c),
            };
        }
    }
}
