namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// A sink that indents the markup it forwards (Serialization 3.1, the <c>indent</c> parameter of the xml and xhtml methods): each
/// child node of an element that has no text child starts on its own line, two spaces deeper than its parent. An element with a text
/// child, and everything inside it, is left as it is, because the whitespace would change its content. The events are kept until
/// <see cref="Flush"/>, which needs them whole to tell an element of mixed content from one without text.
/// </summary>
internal sealed class IndentingXmlSink : IXmlSink
{
    private enum Kind
    {
        Start,
        Namespace,
        Attribute,
        EndAttributes,
        End,
        Text,
        Comment,
        ProcessingInstruction,
    }

    private readonly struct Event
    {
        public Event(
            Kind kind,
            XmlName name = default,
            XmlSymbol first = default,
            XmlSymbol second = default,
            XmlPosition position = default,
            string? text = null,
            XmlTextKind textKind = default
        )
        {
            Kind = kind;
            Name = name;
            First = first;
            Second = second;
            Position = position;
            Text = text;
            TextKind = textKind;
        }

        public Kind Kind { get; }

        public XmlName Name { get; }

        public XmlSymbol First { get; }

        public XmlSymbol Second { get; }

        public XmlPosition Position { get; }

        public string? Text { get; }

        public XmlTextKind TextKind { get; }
    }

    private readonly IXmlSink _inner;
    private readonly HashSet<string>? _suppressed;
    private readonly string _unit;
    private readonly List<Event> _events = [];

    /// <summary>Initializes a new instance of the <see cref="IndentingXmlSink"/> class.</summary>
    /// <param name="inner">The sink that receives the indented markup.</param>
    /// <param name="suppressed">The <c>Q{uri}local</c> keys of the elements that are not indented, nor their descendants; or <see langword="null"/>.</param>
    /// <param name="unit">The string of one indentation level (<c>indent-unit</c>); <see langword="null"/> for two spaces.</param>
    public IndentingXmlSink(IXmlSink inner, HashSet<string>? suppressed = null, string? unit = null)
    {
        _inner = inner;
        _suppressed = suppressed;
        _unit = unit ?? "  ";
    }

    /// <inheritdoc />
    public XmlNameTable Names => _inner.Names;

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration) { }

    /// <inheritdoc />
    public void EndDocument() { }

    /// <inheritdoc />
    public void StartElement(XmlName name, XmlPosition position) =>
        _events.Add(new(Kind.Start, name, position: position));

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) =>
        _events.Add(new(Kind.Namespace, first: prefix, second: uri));

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value) =>
        _events.Add(new(Kind.Attribute, name, text: value.ToString()));

    /// <inheritdoc />
    public void EndAttributes() => _events.Add(new(Kind.EndAttributes));

    /// <inheritdoc />
    public void EndElement(XmlName name) => _events.Add(new(Kind.End, name));

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind)
    {
        if (!text.IsEmpty)
        {
            _events.Add(new(Kind.Text, text: text.ToString(), textKind: kind));
        }
    }

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text) => _events.Add(new(Kind.Comment, text: text.ToString()));

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
        _events.Add(new(Kind.ProcessingInstruction, first: target, text: data.ToString()));

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) { }

    /// <summary>Forwards the kept events, with the line breaks and the indentation added.</summary>
    public void Flush()
    {
        var mixed = FindMixedElements();
        // Per open element: whether it, or an element around it, has a text child (nothing is added inside), and whether it has a child node.
        var open = new List<(bool Plain, bool HasChild)>();
        var element = 0;
        var topLevelNode = false;
        foreach (var e in _events)
        {
            switch (e.Kind)
            {
                case Kind.Start:
                    var plain =
                        mixed[element++] || IsSuppressed(e.Name) || (open.Count > 0 && open[open.Count - 1].Plain);
                    BreakBefore(open, ref topLevelNode);
                    open.Add((plain, false));
                    _inner.StartElement(e.Name, e.Position);
                    break;
                case Kind.Namespace:
                    _inner.NamespaceDeclaration(e.First, e.Second);
                    break;
                case Kind.Attribute:
                    _inner.Attribute(e.Name, e.Text.AsSpan());
                    break;
                case Kind.EndAttributes:
                    _inner.EndAttributes();
                    break;
                case Kind.End:
                    var (isPlain, hasChild) = open[open.Count - 1];
                    open.RemoveAt(open.Count - 1);
                    if (hasChild && !isPlain)
                    {
                        Indent(open.Count);
                    }

                    _inner.EndElement(e.Name);
                    if (open.Count == 0)
                    {
                        topLevelNode = true;
                    }

                    break;
                case Kind.Text:
                    _inner.Text(e.Text.AsSpan(), e.TextKind);
                    topLevelNode = false;
                    break;
                case Kind.Comment:
                    BreakBefore(open, ref topLevelNode);
                    _inner.Comment(e.Text.AsSpan());
                    topLevelNode = open.Count == 0;
                    break;
                default:
                    BreakBefore(open, ref topLevelNode);
                    _inner.ProcessingInstruction(e.First, e.Text.AsSpan());
                    topLevelNode = open.Count == 0;
                    break;
            }
        }

        _events.Clear();
    }

    private bool IsSuppressed(XmlName name) =>
        _suppressed is not null
        && _suppressed.Contains(
            SerializationParameters.NameKey(Names.GetString(name.NamespaceUri), Names.GetString(name.Local))
        );

    // For each element in start order: whether it has a text child.
    private bool[] FindMixedElements()
    {
        var result = new List<bool>();
        var stack = new List<int>();
        foreach (var e in _events)
        {
            switch (e.Kind)
            {
                case Kind.Start:
                    stack.Add(result.Count);
                    result.Add(false);
                    break;
                case Kind.End:
                    stack.RemoveAt(stack.Count - 1);
                    break;
                case Kind.Text when stack.Count > 0:
                    result[stack[stack.Count - 1]] = true;
                    break;
            }
        }

        return result.ToArray();
    }

    // A node that follows another top-level node starts a line, a child of an element that is not plain too.
    private void BreakBefore(List<(bool Plain, bool HasChild)> open, ref bool topLevelNode)
    {
        if (open.Count == 0)
        {
            if (topLevelNode)
            {
                _inner.Text("\n".AsSpan(), XmlTextKind.Text);
            }

            return;
        }

        var (plain, _) = open[open.Count - 1];
        open[open.Count - 1] = (plain, true);
        if (!plain)
        {
            Indent(open.Count);
        }
    }

    private void Indent(int depth) => _inner.Text(IndentationText.Create(_unit, depth).AsSpan(), XmlTextKind.Text);
}
