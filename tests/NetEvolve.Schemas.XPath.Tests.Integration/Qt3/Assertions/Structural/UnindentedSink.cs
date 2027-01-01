namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Structural;

using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// Forwards the events to an inner sink without the white-space-only text that holds a line break, which is the indentation of the
/// expected XML of an <c>assert-xml</c>. White space at the top level of the fragment is forwarded, because the comparison of that white
/// space is decided by the checker.
/// </summary>
internal sealed class UnindentedSink(IXmlSink inner) : IXmlSink
{
    private int _depth;

    public XmlNameTable Names => inner.Names;

    public void StartDocument(in XmlDeclaration declaration) => inner.StartDocument(in declaration);

    public void EndDocument() => inner.EndDocument();

    public void StartElement(XmlName name, XmlPosition position)
    {
        _depth++;
        inner.StartElement(name, position);
    }

    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => inner.NamespaceDeclaration(prefix, uri);

    public void Attribute(XmlName name, ReadOnlySpan<char> value) => inner.Attribute(name, value);

    public void EndAttributes() => inner.EndAttributes();

    public void EndElement(XmlName name)
    {
        _depth--;
        inner.EndElement(name);
    }

    public void Text(ReadOnlySpan<char> text, XmlTextKind kind)
    {
        if (_depth == 0 || !text.IsWhiteSpace() || !text.Contains('\n'))
        {
            inner.Text(text, kind);
        }
    }

    public void Comment(ReadOnlySpan<char> text) => inner.Comment(text);

    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
        inner.ProcessingInstruction(target, data);

    public void Doctype(in XmlDoctypeInfo doctype) => inner.Doctype(in doctype);
}
