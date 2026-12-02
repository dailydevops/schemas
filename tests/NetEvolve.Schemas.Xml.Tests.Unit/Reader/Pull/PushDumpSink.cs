namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Pull;

using System;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>Records the push events as lines, merging consecutive text events, in the format of <see cref="PullDump"/>.</summary>
internal sealed class PushDumpSink : IXmlSink
{
    private readonly StringBuilder _text = new();
    private bool _inText;

    public XmlNameTable Names { get; } = new SpanInterningNameTable(100_000);

    internal StringBuilder Lines { get; } = new();

    public void StartDocument(in XmlDeclaration declaration)
    {
        Flush();
        Lines.Append("SD ").Append(declaration.Version.ToString()).Append('|').Append(declaration.Encoding.ToString());
        Lines.Append('|').Append(declaration.Standalone?.ToString() ?? "-").Append('\n');
    }

    public void EndDocument()
    {
        Flush();
        Lines.Append("ED\n");
    }

    public void StartElement(XmlName name, XmlPosition position)
    {
        Flush();
        Lines.Append("SE ").Append(Format(name)).Append(" @").Append(position).Append('\n');
    }

    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
    {
        Flush();
        Lines.Append("NS ").Append(Names.GetString(prefix)).Append('=').Append(Names.GetString(uri)).Append('\n');
    }

    public void Attribute(XmlName name, ReadOnlySpan<char> value)
    {
        Flush();
        Lines.Append("AT ").Append(Format(name)).Append('=').Append(value.ToString()).Append('\n');
    }

    public void EndAttributes()
    {
        Flush();
        Lines.Append("EA\n");
    }

    public void EndElement(XmlName name)
    {
        Flush();
        Lines.Append("EE ").Append(Format(name)).Append('\n');
    }

    public void Text(ReadOnlySpan<char> text, XmlTextKind kind)
    {
        _inText = true;
        _ = _text.Append(text.ToString());
    }

    public void Comment(ReadOnlySpan<char> text)
    {
        Flush();
        Lines.Append("C ").Append(text.ToString()).Append('\n');
    }

    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data)
    {
        Flush();
        Lines.Append("PI ").Append(Names.GetString(target)).Append('=').Append(data.ToString()).Append('\n');
    }

    public void Doctype(in XmlDoctypeInfo doctype)
    {
        Flush();
        Lines.Append("DT ").Append(doctype.Name.ToString()).Append('\n');
    }

    internal string Finish()
    {
        Flush();
        return Lines.ToString();
    }

    private string Format(XmlName name) =>
        $"{Names.GetString(name.Prefix)}:{Names.GetString(name.Local)}{{{Names.GetString(name.NamespaceUri)}}}";

    private void Flush()
    {
        if (_inText)
        {
            Lines.Append("T ").Append(_text.ToString()).Append('\n');
            _ = _text.Clear();
            _inText = false;
        }
    }
}
