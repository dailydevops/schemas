namespace NetEvolve.Schemas.Xml.Tests.Unit.Model.Mutation;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;

/// <summary>
/// A sink that forwards the events of a pumped tree to a builder and applies one edit on the way: it replaces the value of the attributes
/// of one local name, or drops the elements of one local name with their content. This is the copy-on-write model of the design
/// proposal (#407) built from the public API alone: an edit produces a new immutable tree, the source tree stays as it is.
/// </summary>
internal sealed class RewritingSink(
    XmlTreeBuilder inner,
    string? attribute = null,
    string? replacement = null,
    string? dropElement = null
) : IXmlSink
{
    private int _skipping;

    public XmlNameTable Names => inner.Names;

    public void StartDocument(in XmlDeclaration declaration) => inner.StartDocument(declaration);

    public void EndDocument() => inner.EndDocument();

    public void StartElement(XmlName name, XmlPosition position)
    {
        if (_skipping > 0 || (dropElement is not null && Local(name) == dropElement))
        {
            _skipping++;
            return;
        }

        inner.StartElement(name, position);
    }

    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
    {
        if (_skipping == 0)
        {
            inner.NamespaceDeclaration(prefix, uri);
        }
    }

    public void Attribute(XmlName name, ReadOnlySpan<char> value)
    {
        if (_skipping > 0)
        {
            return;
        }

        inner.Attribute(name, attribute is not null && Local(name) == attribute ? replacement.AsSpan() : value);
    }

    public void EndAttributes()
    {
        if (_skipping == 0)
        {
            inner.EndAttributes();
        }
    }

    public void EndElement(XmlName name)
    {
        if (_skipping > 0)
        {
            _skipping--;
            return;
        }

        inner.EndElement(name);
    }

    public void Text(ReadOnlySpan<char> text, XmlTextKind kind)
    {
        if (_skipping == 0)
        {
            inner.Text(text, kind);
        }
    }

    public void Comment(ReadOnlySpan<char> text)
    {
        if (_skipping == 0)
        {
            inner.Comment(text);
        }
    }

    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data)
    {
        if (_skipping == 0)
        {
            inner.ProcessingInstruction(target, data);
        }
    }

    public void Doctype(in XmlDoctypeInfo doctype) { }

    private string Local(XmlName name) => inner.Names.GetString(name.Local);
}
