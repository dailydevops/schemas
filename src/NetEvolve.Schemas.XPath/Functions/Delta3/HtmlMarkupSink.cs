namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Functions.QNames;
using NetEvolve.Schemas.XPath.Limits;

/// <summary>
/// A sink in front of the html or xhtml sink that applies the parameters which change the content (XSLT and XQuery Serialization 3.1,
/// 6 and 7): <c>include-content-type</c> adds a <c>meta</c> element as first child of the <c>head</c> element (a
/// <c>meta charset</c> element for HTML 5, else <c>http-equiv="Content-Type"</c> with the <c>media-type</c> and the encoding) and
/// drops a <c>meta</c> child of <c>head</c> that declares a content type itself; <c>escape-uri-attributes</c> percent-encodes
/// the characters beyond printable ASCII in the attributes that hold a URI (as <c>fn:escape-html-uri</c> does). The elements are
/// those in no namespace or in the XHTML namespace for the html method, and those in the XHTML namespace for the xhtml method.
/// The character map masks text and attribute values, except an attribute that is URI escaped (Serialization 3.1, 11).
/// </summary>
internal sealed class HtmlMarkupSink : IXmlSink
{
    private const string XhtmlNamespace = "http://www.w3.org/1999/xhtml";

    // The attributes of HTML 4.01 and HTML 5 whose value is a URI, per element (a "*" element stands for every element).
    private static readonly (string Element, string[] Attributes)[] UriAttributes =
    [
        ("a", ["href"]),
        ("applet", ["codebase"]),
        ("area", ["href"]),
        ("audio", ["src"]),
        ("base", ["href"]),
        ("blockquote", ["cite"]),
        ("body", ["background"]),
        ("button", ["formaction"]),
        ("del", ["cite"]),
        ("embed", ["src"]),
        ("form", ["action"]),
        ("frame", ["src", "longdesc"]),
        ("head", ["profile"]),
        ("iframe", ["src", "longdesc"]),
        ("img", ["src", "longdesc", "usemap"]),
        ("input", ["src", "usemap", "formaction"]),
        ("ins", ["cite"]),
        ("link", ["href"]),
        ("object", ["classid", "codebase", "data", "archive", "usemap"]),
        ("q", ["cite"]),
        ("script", ["src"]),
        ("source", ["src"]),
        ("track", ["src"]),
        ("video", ["src", "poster"]),
    ];

    private readonly IXmlSink _inner;
    private readonly bool _xhtml;
    private readonly SerializationParameters _parameters;
    private readonly XPathLimits _limits;
    private readonly Stack<(bool Head, XmlName Name)> _open = new();
    private readonly List<(XmlSymbol Prefix, XmlSymbol Uri)> _bufferedNamespaces = [];
    private readonly List<(XmlName Name, string Value)> _bufferedAttributes = [];
    private string _elementLocal = string.Empty;
    private bool _elementInHtml;
    private bool _buffering;
    private XmlName _bufferedName;
    private XmlPosition _bufferedPosition;
    private int _dropped;

    /// <summary>Initializes a new instance of the <see cref="HtmlMarkupSink"/> class.</summary>
    /// <param name="inner">The sink that writes the markup.</param>
    /// <param name="xhtml"><see langword="true"/> for the xhtml method, <see langword="false"/> for the html method.</param>
    /// <param name="parameters">The serialization parameters.</param>
    /// <param name="limits">The evaluation limits.</param>
    public HtmlMarkupSink(IXmlSink inner, bool xhtml, SerializationParameters parameters, XPathLimits limits)
    {
        _inner = inner;
        _xhtml = xhtml;
        _parameters = parameters;
        _limits = limits;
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
        if (_dropped > 0)
        {
            _dropped++;
            return;
        }

        _elementInHtml = IsHtml(name);
        _elementLocal = Names.GetString(name.Local);
        var parentIsHead = _open.Count > 0 && _open.Peek().Head;
        _open.Push((_elementInHtml && IsLocal(_elementLocal, "head"), name));
        if (_parameters.IncludeContentType && parentIsHead && _elementInHtml && IsLocal(_elementLocal, "meta"))
        {
            _buffering = true;
            _bufferedName = name;
            _bufferedPosition = position;
            _bufferedNamespaces.Clear();
            _bufferedAttributes.Clear();
            return;
        }

        _inner.StartElement(name, position);
    }

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
    {
        if (_dropped > 0)
        {
            return;
        }

        if (_buffering)
        {
            _bufferedNamespaces.Add((prefix, uri));
            return;
        }

        _inner.NamespaceDeclaration(prefix, uri);
    }

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value)
    {
        if (_dropped > 0)
        {
            return;
        }

        if (_buffering)
        {
            _bufferedAttributes.Add((name, value.ToString()));
            return;
        }

        if (_parameters.EscapeUriAttributes && IsUriAttribute(name))
        {
            _inner.Attribute(name, UriEscaping.EscapeHtmlUri(value.ToString(), _limits).AsSpan());
            return;
        }

        _inner.Attribute(name, Mapped(value));
    }

    /// <inheritdoc />
    public void EndAttributes()
    {
        if (_dropped > 0)
        {
            return;
        }

        if (_buffering)
        {
            _buffering = false;
            if (DeclaresContentType())
            {
                _ = _open.Pop();
                _dropped = 1;
                return;
            }

            ReplayBuffered();
            return;
        }

        _inner.EndAttributes();
        var (head, name) = _open.Peek();
        if (_parameters.IncludeContentType && head)
        {
            WriteMeta(name);
        }
    }

    /// <inheritdoc />
    public void EndElement(XmlName name)
    {
        if (_dropped > 0)
        {
            _dropped--;
            return;
        }

        _ = _open.Pop();
        _inner.EndElement(name);
    }

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind)
    {
        if (_dropped == 0)
        {
            _inner.Text(Mapped(text), kind);
        }
    }

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text)
    {
        if (_dropped == 0)
        {
            _inner.Comment(text);
        }
    }

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data)
    {
        if (_dropped == 0)
        {
            _inner.ProcessingInstruction(target, data);
        }
    }

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) => _inner.Doctype(in doctype);

    /// <inheritdoc />
    public override string ToString() => _inner.ToString()!;

    private ReadOnlySpan<char> Mapped(ReadOnlySpan<char> value) =>
        _parameters.CharacterMap is { } map ? map.Mask(value.ToString()).AsSpan() : value;

    private bool IsHtml(XmlName name)
    {
        var uri = Names.GetString(name.NamespaceUri);
        return string.Equals(uri, XhtmlNamespace, StringComparison.Ordinal) || (!_xhtml && uri.Length == 0);
    }

    private static bool IsLocal(string local, string expected) =>
        string.Equals(local, expected, StringComparison.OrdinalIgnoreCase);

    private bool IsUriAttribute(XmlName name)
    {
        if (!_elementInHtml || !name.NamespaceUri.IsEmpty || !name.Prefix.IsEmpty)
        {
            return false;
        }

        var local = Names.GetString(name.Local);
        foreach (var (element, attributes) in UriAttributes)
        {
            if (!IsLocal(_elementLocal, element))
            {
                continue;
            }

            foreach (var attribute in attributes)
            {
                if (IsLocal(local, attribute))
                {
                    return true;
                }
            }

            return false;
        }

        return false;
    }

    // A meta element of the head that names a content type with http-equiv is replaced by the one this sink writes.
    private bool DeclaresContentType()
    {
        foreach (var (name, value) in _bufferedAttributes)
        {
            if (
                name.NamespaceUri.IsEmpty
                && name.Prefix.IsEmpty
                && IsLocal(Names.GetString(name.Local), "http-equiv")
                && IsLocal(value.Trim(), "content-type")
            )
            {
                return true;
            }
        }

        return false;
    }

    private void ReplayBuffered()
    {
        _elementInHtml = true;
        _elementLocal = Names.GetString(_bufferedName.Local);
        _inner.StartElement(_bufferedName, _bufferedPosition);
        foreach (var (prefix, uri) in _bufferedNamespaces)
        {
            _inner.NamespaceDeclaration(prefix, uri);
        }

        foreach (var (name, value) in _bufferedAttributes)
        {
            _inner.Attribute(name, Mapped(value.AsSpan()));
        }

        _inner.EndAttributes();
    }

    private void WriteMeta(XmlName head)
    {
        var charset = _parameters.EncodingName ?? "UTF-8";
        var meta = new XmlName(head.Prefix, Intern("meta"), head.NamespaceUri);
        _inner.StartElement(meta, default);
        if (_parameters.Html5)
        {
            _inner.Attribute(Plain("charset"), charset.AsSpan());
        }
        else
        {
            var media = _parameters.MediaType ?? (_xhtml ? "application/xhtml+xml" : "text/html");
            _inner.Attribute(Plain("http-equiv"), "Content-Type".AsSpan());
            _inner.Attribute(Plain("content"), (media + "; charset=" + charset).AsSpan());
        }

        _inner.EndAttributes();
        _inner.EndElement(meta);
    }

    private XmlName Plain(string local) => new(default, Intern(local), default);

    private XmlSymbol Intern(string text) =>
        Names.TryIntern(text.AsSpan(), out var symbol) is XmlNameTableStatus.Ok
            ? symbol
            : throw SerializeErrors.InvalidParameter();
}
