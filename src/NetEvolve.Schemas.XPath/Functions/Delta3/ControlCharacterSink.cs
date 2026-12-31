namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// A sink that handles the control characters of XPath 4.0 strings (Functions and Operators 4.0, XML 1.1 characters; #3470) on their way
/// into the markup of the xml, xhtml, and html methods: a character of U+0001 to U+001F other than tab, line feed, and carriage return
/// is an error (SERE0006) when the markup is XML 1.0, and every one of them and U+007F to U+009F is written as a character reference
/// otherwise. A comment, a processing instruction, and a CDATA section cannot hold a character reference, so a control character there is
/// always SERE0006. When asked to, a carriage return in text and attribute values is written as the reference <c>&amp;#xD;</c> as well; it is
/// permitted in both versions of XML, so it is never rejected. Everything else is forwarded unchanged.
/// </summary>
/// <remarks>
/// The writer behind the sink refuses what XML 1.0 does not permit and escapes the ampersand of a written reference, so a character that is
/// to become a reference is masked with a marker that holds a random token of this serialization; <see cref="Restore"/> turns the markers of the
/// finished markup into the references. The token cannot be guessed, so no text of the input can imitate a marker.
/// </remarks>
internal sealed class ControlCharacterSink : IXmlSink
{
    private readonly IXmlSink _inner;
    private readonly bool _reject;
    private readonly bool _carriageReturn;
    private readonly string _token = Guid.NewGuid().ToString("N");
    private readonly bool[] _used = new bool[0xA0];

    /// <summary>Initializes a new instance of the <see cref="ControlCharacterSink"/> class.</summary>
    /// <param name="inner">The sink that receives the markup.</param>
    /// <param name="reject"><see langword="true"/> for XML 1.0 markup, which cannot hold the C0 control characters at all.</param>
    /// <param name="carriageReturn"><see langword="true"/> to write a carriage return of text and attribute values as <c>&amp;#xD;</c>.</param>
    public ControlCharacterSink(IXmlSink inner, bool reject, bool carriageReturn = false)
    {
        _inner = inner;
        _reject = reject;
        _carriageReturn = carriageReturn;
    }

    /// <inheritdoc />
    public XmlNameTable Names => _inner.Names;

    /// <summary>Replaces the markers of the finished markup with the character references they stand for.</summary>
    /// <param name="markup">The markup that the sinks wrote.</param>
    /// <returns>The markup with the references.</returns>
    public string Restore(string markup)
    {
        var result = new StringBuilder(markup);
        for (var code = 0; code < _used.Length; code++)
        {
            if (_used[code])
            {
                _ = result.Replace(Marker(code), "&#x" + code.ToString("X", CultureInfo.InvariantCulture) + ";");
            }
        }

        return result.ToString();
    }

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration) => _inner.StartDocument(in declaration);

    /// <inheritdoc />
    public void EndDocument() => _inner.EndDocument();

    /// <inheritdoc />
    public void StartElement(XmlName name, XmlPosition position) => _inner.StartElement(name, position);

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => _inner.NamespaceDeclaration(prefix, uri);

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value) => _inner.Attribute(name, Mask(value));

    /// <inheritdoc />
    public void EndAttributes() => _inner.EndAttributes();

    /// <inheritdoc />
    public void EndElement(XmlName name) => _inner.EndElement(name);

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind) =>
        _inner.Text(kind == XmlTextKind.CData ? Reject(text) : Mask(text), kind);

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text) => _inner.Comment(Reject(text));

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
        _inner.ProcessingInstruction(target, Reject(data));

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) => _inner.Doctype(in doctype);

    private static bool IsControl(char c) => c < ' ' ? c is not ('\t' or '\n' or '\r') : c >= '\u007F' && c <= '\u009F';

    private bool IsMasked(char c) => IsControl(c) || (_carriageReturn && c == '\r');

    private string Marker(int code) => "~" + _token + code.ToString("X2", CultureInfo.InvariantCulture) + "~";

    // A control character in a comment, a processing instruction, or a CDATA section has no reference to stand for it.
    private static ReadOnlySpan<char> Reject(ReadOnlySpan<char> text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (IsControl(text[i]))
            {
                throw SerializeErrors.CharacterNotPermitted();
            }
        }

        return text;
    }

    private ReadOnlySpan<char> Mask(ReadOnlySpan<char> text)
    {
        var first = -1;
        for (var i = 0; i < text.Length; i++)
        {
            if (IsMasked(text[i]))
            {
                first = i;
                break;
            }
        }

        if (first < 0)
        {
            return text;
        }

        var masked = new StringBuilder(text.Length + 40);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (!IsMasked(c))
            {
                _ = masked.Append(c);
                continue;
            }

            // U+007F to U+009F are characters of XML 1.0, but are written as references in every version.
            if (c < ' ' && c != '\r' && _reject)
            {
                throw SerializeErrors.CharacterNotPermitted();
            }

            _used[c] = true;
            _ = masked.Append(Marker(c));
        }

        return masked.ToString().AsSpan();
    }
}
