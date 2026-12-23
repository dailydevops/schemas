namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Buffers;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Traversal;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.Xml.Writer;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:serialize</c> (Functions and Operators 3.1, 14.8 and XSLT and XQuery Serialization 3.1): the sequence normalized (arrays
/// flattened, a document node replaced by its children, adjacent atomic values separated by one space) and written with the xml, the text, the xhtml or
/// the html method. The parameters come from a map or from an <c>output:serialization-parameters</c> element.
/// </summary>
/// <remarks>
/// Limitation: of the parameters <c>method</c>, <c>omit-xml-declaration</c> (the default is yes, as for the function), <c>indent</c> (xml,
/// xhtml, and json), <c>item-separator</c>, <c>allow-duplicate-names</c>, <c>json-node-output-method</c>, and <c>use-character-maps</c>
/// (text, json, and adaptive) take effect; the character maps do not reach the markup of the xml, xhtml, and html methods.
/// <c>suppress-indentation</c> takes effect wherever <c>indent</c> does, and <c>cdata-section-elements</c> in the xml method only; the
/// <c>version</c> and <c>standalone</c> are written in the XML declaration (xml and xhtml), and <c>doctype-system</c> with <c>doctype-public</c> is written as a document type declaration when the xml method serializes one element (the public identifier alone is ignored); the
/// html and xhtml doctype parameters and the other parameters are read and ignored. The <c>encoding</c> is written in the XML declaration, and a character it cannot represent is written as a character
/// reference in the text and the attribute values of the xml, xhtml, and html methods (in a CDATA section the section is closed around it); in a comment, a processing instruction, a name, or the text method it is an error (SERE0008), and an unknown encoding is SESU0007. The
/// <c>normalization-form</c> (NFC, NFD, NFKC, NFKD, or none; any other form is SESU0011) is applied to the result of every method. The result is a string, so <c>byte-order-mark</c> is checked but has no observable effect. The html method is not
/// indented, and the json and adaptive methods ignore the <c>encoding</c>, so a JSON string is never escaped for a narrow encoding. The xhtml method writes the empty-element
/// forms of the XHTML namespace but adds no doctype and no content-type <c>meta</c> element; the html method follows HTML 5 (no XML declaration, void elements without end tag, raw <c>script</c> and <c>style</c> text, minimized boolean attributes) and likewise adds neither. The QT3 cases of
/// fn-serialize stay excluded: they are written in XPath 3.1 syntax, which the QT3 runner does not compile.
/// </remarks>
internal sealed class SerializeFunction : Delta3Function
{
    private static readonly SourceSpan NoLocation = new(-1, 0);

    private const int MaxDistinctNames = 1_000_000;
    private const string Wrapper = "w";

    /// <summary>Initializes a new instance of the <see cref="SerializeFunction"/> class.</summary>
    /// <param name="withParameters"><see langword="true"/> for the two-argument form.</param>
    public SerializeFunction(bool withParameters)
        : base("serialize", withParameters ? 2 : 1, withParameters ? 2 : 1, Declared(withParameters)) { }

    /// <inheritdoc />
    /// <exception cref="Errors.XPathException">A parameter or the method is invalid or unsupported, or an item cannot be serialized.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var parameters =
            invocation.Arguments.Length > 1
                ? SerializationParameters.Read(invocation.Arguments[1])
                : SerializationParameters.Default;
        invocation.Result = XdmSequence.Create(
            XdmItem.FromString(SerializeItems(invocation.Arguments[0], parameters, invocation.Context.Limits))
        );
        return XPathEvaluationStatus.Ok;
    }

    /// <summary>Serializes a sequence with the method of the parameters.</summary>
    /// <param name="items">The sequence.</param>
    /// <param name="parameters">The serialization parameters.</param>
    /// <param name="limits">The evaluation limits.</param>
    /// <returns>The serialized text.</returns>
    /// <exception cref="Errors.XPathException">An item cannot be serialized with the method.</exception>
    internal static string SerializeItems(in XdmSequence items, SerializationParameters parameters, XPathLimits limits)
    {
        switch (parameters.Method)
        {
            case SerializationMethod.Json:
                return SerializationEncoding.Normalize(
                    JsonSerialization.Serialize(in items, parameters, limits),
                    parameters.NormalizationForm
                );
            case SerializationMethod.Adaptive:
                return SerializationEncoding.Normalize(
                    AdaptiveSerialization.Serialize(in items, parameters, limits),
                    parameters.NormalizationForm
                );
            case SerializationMethod.Xhtml:
            case SerializationMethod.Html:
                return SerializeMarkup(in items, parameters, limits);
            case SerializationMethod.Text:
                var text = new StringBuilder();
                var previous = false;
                for (var i = 0; i < items.Count; i++)
                {
                    Write(items[i], parameters, null, text, ref previous, limits, 1);
                }

                return text.ToString();
            default:
                return SerializeXml(in items, parameters, limits);
        }
    }

    private static string SerializeMarkup(in XdmSequence items, SerializationParameters parameters, XPathLimits limits)
    {
        var html = parameters.Method == SerializationMethod.Html;
        var names = new SpanInterningNameTable(MaxDistinctNames);
        IXmlSink sink = html ? new HtmlSerializationSink(names) : new XhtmlSerializationSink(names);
        var indenting = parameters.Indent && !html ? new IndentingXmlSink(sink, parameters.SuppressIndentation) : null;
        var target = indenting is null ? sink : (IXmlSink)indenting;
        var previous = false;
        var none = new StringBuilder();
        for (var i = 0; i < items.Count; i++)
        {
            Write(items[i], parameters, target, none, ref previous, limits, 1);
        }

        indenting?.Flush();
        var markup = SerializationEncoding.ApplyToMarkup(sink.ToString()!, parameters, null);
        return parameters.OmitDeclaration || html ? markup : Declaration(parameters) + markup;
    }

    private static string SerializeXml(in XdmSequence items, SerializationParameters parameters, XPathLimits limits)
    {
        var output = new CharBuffer();
        using var writer = new XmlWriter(output, new SpanInterningNameTable(MaxDistinctNames));
        var builder = new StringBuilder();
        var wrapper = writer.Names.Intern(string.Empty, Wrapper, string.Empty);
        var declaration = new XmlDeclaration(string.Empty, string.Empty, null);
        writer.StartDocument(in declaration);
        writer.StartElement(wrapper, default);
        writer.EndAttributes();

        var indenting = parameters.Indent ? new IndentingXmlSink(writer, parameters.SuppressIndentation) : null;
        var target = indenting is null ? (IXmlSink)writer : indenting;
        if (parameters.CdataSectionElements is { } cdata)
        {
            target = new CdataSectionSink(target, cdata);
        }

        if (parameters.CharacterMap is { } characterMap)
        {
            target = new CharacterMapSink(target, characterMap);
        }

        var previous = false;
        for (var i = 0; i < items.Count; i++)
        {
            Write(items[i], parameters, target, builder, ref previous, limits, 1);
        }

        indenting?.Flush();
        writer.EndElement(wrapper);
        writer.EndDocument();
        // The placeholders of the character map stand for replacement strings that are written as they are.
        var written = SerializationEncoding.ApplyToMarkup(
            output.ToString(),
            parameters,
            parameters.CharacterMap is null ? null : static c => c >= '\uE000' && c <= '\uF8FF'
        );
        if (parameters.CharacterMap is { } restored)
        {
            written = restored.Restore(written);
        }

        // The writer emits no declaration here, so the result is "<w>...</w>" or "<w/>"; strip the wrapper by length.
        var body = written.Equals("<w/>", StringComparison.Ordinal)
            ? string.Empty
            : written.Substring(3, written.Length - 7);
        var prolog = parameters.OmitDeclaration ? string.Empty : Declaration(parameters);
        return prolog + Doctype(in items, parameters, body) + body;
    }

    // The XML declaration: the version (default 1.0), the encoding the result is delivered in, and the standalone pseudo-attribute.
    private static string Declaration(SerializationParameters parameters) =>
        "<?xml version=\""
        + (parameters.Version ?? "1.0")
        + "\" encoding=\""
        + (parameters.EncodingName ?? "UTF-8")
        + "\""
        + (
            parameters.Standalone is { } standalone
                ? (standalone ? " standalone=\"yes\"" : " standalone=\"no\"")
                : string.Empty
        )
        + "?>";

    // The document type declaration (XSLT and XQuery Serialization 3.1, 6.1): written only when a system identifier is given and the result
    // is one element, directly or as the only child of a document node; the public identifier alone is ignored.
    private static string Doctype(in XdmSequence items, SerializationParameters parameters, string body)
    {
        if (parameters.DoctypeSystem is not { } system || !HasSingleElement(in items))
        {
            return string.Empty;
        }

        // The root element follows any comments and processing instructions of the document node.
        var start = 0;
        while (start < body.Length - 1 && !(body[start] == '<' && body[start + 1] is not ('!' or '?')))
        {
            while (start < body.Length && body[start] != '>')
            {
                start++;
            }

            start++;
        }

        start++;
        var end = start;
        while (end < body.Length && body[end] is not (' ' or '/' or '>' or '\t' or '\r' or '\n'))
        {
            end++;
        }

        var identifiers = parameters.DoctypePublic is { } publicId
            ? " PUBLIC " + Quote(publicId) + " " + Quote(system)
            : " SYSTEM " + Quote(system);
        return new StringBuilder("<!DOCTYPE ")
            .Append(body, start, end - start)
            .Append(identifiers)
            .Append('>')
            .ToString();
    }

    private static string Quote(string value) =>
        value.AsSpan().IndexOf('"') >= 0 ? "'" + value + "'" : "\"" + value + "\"";

    private static bool HasSingleElement(in XdmSequence items)
    {
        if (items.Count != 1 || !items[0].TryGetNode(out var node))
        {
            return false;
        }

        if (node.Node.Kind == XmlNodeKind.Element)
        {
            return true;
        }

        if (node.Node.Kind != XmlNodeKind.Document)
        {
            return false;
        }

        var elements = 0;
        for (var child = node.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element)
            {
                elements++;
            }
            else if (child.Kind == XmlNodeKind.Text)
            {
                return false;
            }
        }

        return elements == 1;
    }

    private static XPathParameterType[] Declared(bool withParameters) =>
        withParameters ? [Items, new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)] : [Items];

    // writer is null for the text method, which collects in builder.
    private static void Write(
        in XdmItem item,
        SerializationParameters parameters,
        IXmlSink? writer,
        StringBuilder builder,
        ref bool previous,
        XPathLimits limits,
        int depth
    )
    {
        limits.ThrowIfTooDeep(depth, NoLocation);
        if (item.TryGetFunction(out var function))
        {
            if (function is not XdmArray array)
            {
                throw SerializeErrors.NotSerializable();
            }

            for (var member = 0; member < array.Size; member++)
            {
                var values = array[member];
                for (var j = 0; j < values.Count; j++)
                {
                    Write(values[j], parameters, writer, builder, ref previous, limits, depth + 1);
                }
            }

            return;
        }

        if (item.TryGetNode(out var node))
        {
            // With an item separator every adjacent pair of items is separated; without one only two adjacent atomic values are.
            if (previous && parameters.ItemSeparator is { } separator)
            {
                AppendRaw(separator, writer, builder);
            }

            previous = parameters.ItemSeparator is not null;
            WriteNode(node.Node, parameters, writer, builder);
            return;
        }

        var value = StringFunction.OfAtomic(in item);
        if (previous)
        {
            AppendRaw(parameters.ItemSeparator ?? " ", writer, builder);
        }

        previous = true;
        if (writer is null)
        {
            _ = builder.Append(TextOf(value, parameters));
        }
        else
        {
            writer.Text(value, XmlTextKind.Text);
        }
    }

    // The text method: character map replacements are written as they are, the other text is normalized and checked.
    private static string TextOf(string value, SerializationParameters parameters) =>
        parameters.CharacterMap is { } map
            ? map.Apply(value, part => SerializationEncoding.ApplyToText(part, parameters))
            : SerializationEncoding.ApplyToText(value, parameters);

    private static void AppendRaw(string value, IXmlSink? writer, StringBuilder builder)
    {
        if (writer is null)
        {
            _ = builder.Append(value);
        }
        else
        {
            writer.Text(value, XmlTextKind.Text);
        }
    }

    private static void WriteNode(
        XmlNode node,
        SerializationParameters parameters,
        IXmlSink? writer,
        StringBuilder builder
    )
    {
        if (node.Kind is XmlNodeKind.Attribute or XmlNodeKind.Namespace)
        {
            throw SerializeErrors.NotSerializable();
        }

        if (writer is null)
        {
            _ = builder.Append(TextOf(node.StringValue, parameters));
        }
        else if (node.Kind == XmlNodeKind.Document)
        {
            for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
            {
                XmlTreePump.Pump(child, writer);
            }
        }
        else
        {
            XmlTreePump.Pump(node, writer);
        }
    }

    // ponytail: a plain growing array, because ArrayBufferWriter<T> is missing on netstandard2.0.
    private sealed class CharBuffer : IBufferWriter<char>
    {
        private char[] _chars = new char[256];
        private int _length;

        public void Advance(int count) => _length += count;

        public Memory<char> GetMemory(int sizeHint = 0)
        {
            Grow(sizeHint);
            return _chars.AsMemory(_length);
        }

        public Span<char> GetSpan(int sizeHint = 0)
        {
            Grow(sizeHint);
            return _chars.AsSpan(_length);
        }

        public override string ToString() => new(_chars, 0, _length);

        private void Grow(int sizeHint)
        {
            var needed = _length + Math.Max(sizeHint, 1);
            if (needed > _chars.Length)
            {
                Array.Resize(ref _chars, Math.Max(needed, _chars.Length * 2));
            }
        }
    }
}
