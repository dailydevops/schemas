namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// A sink in front of the canonicalizing writer that refuses a namespace URI that is relative (Canonical XML 1.1, 3.3: an implementation
/// raises an error for it, which Serialization 4.0 turns into <c>SERE0024</c>); every event is forwarded unchanged.
/// </summary>
internal sealed class CanonicalXmlGuardSink : IXmlSink
{
    private readonly IXmlSink _inner;

    /// <summary>Initializes a new instance of the <see cref="CanonicalXmlGuardSink"/> class.</summary>
    /// <param name="inner">The sink that receives the events.</param>
    public CanonicalXmlGuardSink(IXmlSink inner) => _inner = inner;

    /// <inheritdoc />
    public XmlNameTable Names => _inner.Names;

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration) => _inner.StartDocument(in declaration);

    /// <inheritdoc />
    public void EndDocument() => _inner.EndDocument();

    /// <inheritdoc />
    public void StartElement(XmlName name, XmlPosition position)
    {
        Check(name.NamespaceUri);
        _inner.StartElement(name, position);
    }

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
    {
        Check(uri);
        _inner.NamespaceDeclaration(prefix, uri);
    }

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value)
    {
        Check(name.NamespaceUri);
        _inner.Attribute(name, value);
    }

    /// <inheritdoc />
    public void EndAttributes() => _inner.EndAttributes();

    /// <inheritdoc />
    public void EndElement(XmlName name) => _inner.EndElement(name);

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind) => _inner.Text(text, kind);

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text) => _inner.Comment(text);

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
        _inner.ProcessingInstruction(target, data);

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) => _inner.Doctype(in doctype);

    // A URI is absolute when it starts with a scheme: a letter, then letters, digits, plus, minus, or dot, and a colon.
    private void Check(XmlSymbol uri)
    {
        if (uri.IsEmpty)
        {
            return;
        }

        var text = Names.GetString(uri);
        if (text.Length == 0 || IsAbsolute(text))
        {
            return;
        }

        throw SerializeErrors.CanonicalizationFailed();
    }

    private static bool IsAbsolute(string text)
    {
        if (!IsLetter(text[0]))
        {
            return false;
        }

        for (var i = 1; i < text.Length; i++)
        {
            var c = text[i];
            if (c == ':')
            {
                return true;
            }

            if (!IsLetter(c) && c is not (>= '0' and <= '9') && c is not ('+' or '-' or '.'))
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsLetter(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z');
}
