namespace NetEvolve.Schemas.Xml;

using System;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>The sink of <see cref="XmlPullReader"/>: it copies the events of one pump into a queue the facade then walks.</summary>
/// <remarks>Consecutive text events merge into one entry. The characters of all entries share one buffer.</remarks>
internal sealed class XmlPullEventQueue(XmlNameTable names) : IXmlSink
{
    private Entry[] _entries = new Entry[16];
    private char[] _chars = new char[256];
    private int _charCount;

    public XmlNameTable Names { get; } = names;

    internal int Count { get; private set; }

    internal ref readonly Entry this[int index] => ref _entries[index];

    internal ReadOnlySpan<char> Slice(int start, int length) => new(_chars, start, length);

    internal void Reset()
    {
        Count = 0;
        _charCount = 0;
    }

    public void StartDocument(in XmlDeclaration declaration)
    {
        var version = Store(declaration.Version);
        var encoding = Store(declaration.Encoding);
        ref var entry = ref Add(XmlEventKind.StartDocument);
        entry.Start = version;
        entry.Length = declaration.Version.Length;
        entry.AuxStart = encoding;
        entry.AuxLength = declaration.Encoding.Length;
        entry.Standalone = declaration.Standalone;
    }

    public void EndDocument() => _ = Add(XmlEventKind.EndDocument);

    public void StartElement(XmlName name, XmlPosition position)
    {
        ref var entry = ref Add(XmlEventKind.StartElement);
        entry.Name = name;
        entry.Position = position;
    }

    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
    {
        ref var entry = ref Add(XmlEventKind.NamespaceDeclaration);
        entry.Name = new XmlName(prefix, default, uri);
    }

    public void Attribute(XmlName name, ReadOnlySpan<char> value)
    {
        var start = Store(value);
        ref var entry = ref Add(XmlEventKind.Attribute);
        entry.Name = name;
        entry.Start = start;
        entry.Length = value.Length;
    }

    public void EndAttributes() => _ = Add(XmlEventKind.EndAttributes);

    public void EndElement(XmlName name)
    {
        ref var entry = ref Add(XmlEventKind.EndElement);
        entry.Name = name;
    }

    public void Text(ReadOnlySpan<char> text, XmlTextKind kind)
    {
        if (Count > 0 && _entries[Count - 1].Kind == XmlEventKind.Text)
        {
            // Nothing else stored characters since the previous text entry, so its characters end the buffer.
            _ = Store(text);
            _entries[Count - 1].Length += text.Length;
            return;
        }

        var start = Store(text);
        ref var entry = ref Add(XmlEventKind.Text);
        entry.Start = start;
        entry.Length = text.Length;
        entry.TextKind = kind;
    }

    public void Comment(ReadOnlySpan<char> text)
    {
        var start = Store(text);
        ref var entry = ref Add(XmlEventKind.Comment);
        entry.Start = start;
        entry.Length = text.Length;
    }

    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data)
    {
        var start = Store(data);
        ref var entry = ref Add(XmlEventKind.ProcessingInstruction);
        entry.Name = new XmlName(default, target, default);
        entry.Start = start;
        entry.Length = data.Length;
    }

    public void Doctype(in XmlDoctypeInfo doctype)
    {
        var start = Store(doctype.Name);
        ref var entry = ref Add(XmlEventKind.Doctype);
        entry.Start = start;
        entry.Length = doctype.Name.Length;
    }

    private ref Entry Add(XmlEventKind kind)
    {
        if (Count == _entries.Length)
        {
            Array.Resize(ref _entries, Count * 2);
        }

        ref var entry = ref _entries[Count++];
        entry = default;
        entry.Kind = kind;
        return ref entry;
    }

    private int Store(ReadOnlySpan<char> text)
    {
        var start = _charCount;
        if (_charCount + text.Length > _chars.Length)
        {
            Array.Resize(ref _chars, Math.Max(_chars.Length * 2, _charCount + text.Length));
        }

        text.CopyTo(_chars.AsSpan(_charCount));
        _charCount += text.Length;
        return start;
    }

    internal struct Entry
    {
        internal XmlEventKind Kind;
        internal XmlTextKind TextKind;
        internal XmlName Name;
        internal XmlPosition Position;
        internal int Start;
        internal int Length;
        internal int AuxStart;
        internal int AuxLength;
        internal bool? Standalone;
    }
}
