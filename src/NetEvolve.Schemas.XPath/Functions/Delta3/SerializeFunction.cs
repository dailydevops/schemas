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
/// <para>
/// Limitation: of the parameters <c>method</c>, <c>omit-xml-declaration</c> (the default is yes, as for the function), <c>indent</c> (xml,
/// xhtml, and json), <c>item-separator</c>, <c>allow-duplicate-names</c>, <c>json-node-output-method</c>, <c>use-character-maps</c>,
/// and <c>undeclare-prefixes</c> (xml and xhtml of version 1.1) take effect.
/// <c>suppress-indentation</c> takes effect wherever <c>indent</c> does, and <c>cdata-section-elements</c> in the xml method only; the
/// <c>version</c> and <c>standalone</c> are written in the XML declaration (xml and xhtml), and <c>doctype-system</c> with <c>doctype-public</c> is written as a document type declaration when the xml method serializes one element (the public identifier alone is ignored); the
/// other parameters are read and ignored. The html and xhtml methods write the doctype parameters (<c>doctype-public</c>, <c>doctype-system</c>), <c>&lt;!DOCTYPE html&gt;</c> for an <c>html</c> root of HTML 5 (<c>html-version</c>), the content-type <c>meta</c> element (<c>include-content-type</c>, <c>media-type</c>), and the escaped URI attributes (<c>escape-uri-attributes</c>). The <c>encoding</c> is written in the XML declaration, and a character it cannot represent is written as a character
/// reference in the text and the attribute values of the xml, xhtml, and html methods (in a CDATA section the section is closed around it); in a comment, a processing instruction, a name, or the text method it is an error (SERE0008), and an unknown encoding is SESU0007. The
/// <c>normalization-form</c> (NFC, NFD, NFKC, NFKD, or none; any other form is SESU0011) is applied to the result of every method. The result is a string, so <c>byte-order-mark</c> is checked but has no observable effect. Under <see cref="SerializationProfile.V40"/> the <c>line-ending</c> replaces every line feed of the xml, xhtml, html, text, and json results (not a character reference such as <c>&amp;#xA;</c>). Under the same profile <c>indent-unit</c> is the string of one indentation level of the xml, xhtml, and json methods, and <c>indent-attributes</c> puts the attributes of an indented xml or xhtml start tag on lines of their own. The html method is not
/// indented, and the json and adaptive methods ignore the <c>encoding</c>, so a JSON string is never escaped for a narrow encoding. The xhtml method writes the empty-element
/// forms of the XHTML namespace like the html method; the html method follows HTML 5 (no XML declaration, void elements without end tag, raw <c>script</c> and <c>style</c> text, minimized boolean attributes). The QT3 cases of
/// fn-serialize stay excluded: they are written in XPath 3.1 syntax, which the QT3 runner does not compile.
/// </para>
/// <para>
/// Under <see cref="SerializationProfile.V40"/> <c>canonical</c> gives the canonical form of Serialization 4.0 and ignores every other
/// parameter but <c>normalization-form</c> (and, for xhtml, <c>html-version</c>, <c>include-content-type</c>, and <c>media-type</c>; for json, <c>json-lines</c> and
/// <c>json-node-output-method</c>). The xml and xhtml methods write Canonical XML 1.1 with comments of the sequence, which must be one well-formed document
/// (one element, with comments and processing instructions around it) without a relative namespace URI. The json method follows RFC 8785: map entries sorted by
/// the UTF-16 code units of the key, numbers as <c>xs:double</c> in the ECMAScript form, and the minimal string escapes; NaN, an infinity, and an unpaired surrogate
/// fail. A failure is <c>SERE0024</c>. The other methods have no canonical form, and the parameter is <c>SERE0024</c> for them rather than ignored, so a result
/// never claims to be canonical when it is not. The UTF-8 octets of the canonical form are a string here, so <c>encoding</c> has no effect.
/// </para>
/// </remarks>
internal sealed class SerializeFunction : Delta3Function
{
    private static readonly SourceSpan NoLocation = new(-1, 0);

    private const int MaxDistinctNames = 1_000_000;
    private const string Wrapper = "w";

    private readonly bool _version40;

    /// <summary>Initializes a new instance of the <see cref="SerializeFunction"/> class.</summary>
    /// <param name="withParameters"><see langword="true"/> for the two-argument form.</param>
    /// <param name="version40"><see langword="true"/> for the XPath 4.0 function, which reads the parameters of Serialization 4.0 (#2989).</param>
    public SerializeFunction(bool withParameters, bool version40 = false)
        : base("serialize", withParameters ? 2 : 1, withParameters ? 2 : 1, Declared(withParameters)) =>
        _version40 = version40;

    /// <inheritdoc />
    public override XPathVersionMask Versions => _version40 ? XPathVersionMask.V40 : base.Versions;

    /// <inheritdoc />
    /// <exception cref="Errors.XPathException">A parameter or the method is invalid or unsupported, or an item cannot be serialized.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var parameters =
            invocation.Arguments.Length > 1
                ? SerializationParameters.Read(
                    invocation.Arguments[1],
                    _version40 ? SerializationProfile.V40 : SerializationProfile.V31
                )
            : _version40 ? SerializationParameters.Read(XdmSequence.Empty, SerializationProfile.V40)
            : SerializationParameters.Default;
        if (_version40)
        {
            CheckDeclarationParameters(parameters);
        }

        invocation.Result = XdmSequence.Create(
            XdmItem.FromString(SerializeItems(invocation.Arguments[0], parameters, invocation.Context.Limits))
        );
        return XPathEvaluationStatus.Ok;
    }

    // Serialization 3.1, 5.1.2 (SEPM0009): the xml and xhtml methods cannot omit the XML declaration (which the function does unless told otherwise)
    // and write its standalone value, or a version other than 1.0 with a doctype-system. The canonical form ignores these parameters. Only the
    // XPath 4.0 function checks: the parameters are shared with the XSLT host, whose default for omit-xml-declaration is the opposite.
    private static void CheckDeclarationParameters(SerializationParameters parameters)
    {
        if (
            parameters.Canonical
            || parameters.Method is not (SerializationMethod.Xml or SerializationMethod.Xhtml)
            || !parameters.OmitDeclaration
        )
        {
            return;
        }

        if (
            parameters.Standalone.HasValue
            || (
                parameters.DoctypeSystem is not null
                && parameters.Version is { } version
                && !string.Equals(version, "1.0", StringComparison.Ordinal)
            )
        )
        {
            throw SerializeErrors.OmittedDeclarationConflict();
        }
    }

    /// <summary>Serializes a sequence with the method of the parameters.</summary>
    /// <param name="items">The sequence.</param>
    /// <param name="parameters">The serialization parameters.</param>
    /// <param name="limits">The evaluation limits.</param>
    /// <returns>The serialized text.</returns>
    /// <exception cref="Errors.XPathException">An item cannot be serialized with the method.</exception>
    internal static string SerializeItems(in XdmSequence items, SerializationParameters parameters, XPathLimits limits)
    {
        // canonical (Serialization 4.0): every other parameter is ignored but the normalization form (and, for json, json-lines and
        // json-node-output-method), so the line ending and the other post-processing steps do not apply.
        if (parameters.Canonical)
        {
            return SerializeCanonical(in items, parameters, limits);
        }

        var serialized = SerializeCore(in items, parameters, limits);
        // Serialization 4.0 line-ending: every U+000A written is replaced, after character mapping and normalization. A
        // character reference such as &#xA; is text at this point and therefore not touched. The adaptive method has no such parameter.
        return
            parameters.LineEnding is { } lineEnding
            && lineEnding != "\n"
            && parameters.Method != SerializationMethod.Adaptive
            ? new StringBuilder(serialized).Replace("\n", lineEnding).ToString()
            : serialized;
    }

    private static string SerializeCanonical(
        in XdmSequence items,
        SerializationParameters parameters,
        XPathLimits limits
    )
    {
        switch (parameters.Method)
        {
            case SerializationMethod.Json:
                return SerializationEncoding.Normalize(
                    JsonSerialization.Serialize(in items, parameters, limits),
                    parameters.NormalizationForm
                );
            case SerializationMethod.Xml:
            case SerializationMethod.Xhtml:
                return SerializeCanonicalXml(in items, parameters, limits);
            default:
                // No other method has a canonical form; a result that only claims to be canonical is not handed out.
                throw SerializeErrors.CanonicalNotApplicable();
        }
    }

    // Canonical XML 1.1 with comments (Serialization 4.0, xml and xhtml): the normalized sequence goes straight into the canonicalizing
    // writer, which refuses what is not one well-formed document (several elements, text outside the root, no element). The xhtml
    // method adds the content type meta element first, as the html-version, include-content-type, and media-type parameters ask.
    private static string SerializeCanonicalXml(
        in XdmSequence items,
        SerializationParameters parameters,
        XPathLimits limits
    )
    {
        var output = new CharBuffer();
        try
        {
            var names = new SpanInterningNameTable(MaxDistinctNames);
            using var writer = new XmlWriter(
                output,
                names,
                new XmlWriterOptions(canonicalization: XmlCanonicalizationMethod.Xml11WithComments)
            );
            IXmlSink target = new CanonicalXmlGuardSink(writer);
            var declaration = new XmlDeclaration(string.Empty, string.Empty, null);
            target.StartDocument(in declaration);
            if (parameters.Method == SerializationMethod.Xhtml)
            {
                target = new HtmlMarkupSink(target, true, parameters.ForCanonicalMarkup(), limits);
            }

            var plain = SerializationParameters.ForNode(SerializationMethod.Xml);
            var previous = false;
            var none = new StringBuilder();
            for (var i = 0; i < items.Count; i++)
            {
                Write(items[i], plain, target, none, ref previous, limits, 1);
            }

            target.EndDocument();
        }
        catch (XmlWriteException)
        {
            throw SerializeErrors.CanonicalizationFailed();
        }

        return SerializationEncoding.Normalize(output.ToString(), parameters.NormalizationForm);
    }

    private static string SerializeCore(in XdmSequence items, SerializationParameters parameters, XPathLimits limits)
    {
        // XML 1.0 cannot undeclare a prefix (Serialization 3.1, 5.1.6).
        if (
            parameters.UndeclarePrefixes
            && parameters.Method is SerializationMethod.Xml or SerializationMethod.Xhtml
            && parameters.Version is null or "1.0"
        )
        {
            throw SerializeErrors.UndeclarePrefixesNeedsXml11();
        }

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
            case SerializationMethod.Csv:
                return CsvSerialization.Serialize(in items, parameters, limits);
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
        IXmlSink sink = html
            ? new HtmlSerializationSink(names, parameters.IsVersion40 && parameters.Html5)
            : new XhtmlSerializationSink(names);

        // XPath 4.0 strings may hold control characters: XHTML is XML, so version 1.0 rejects them, and HTML writes them as references (#3470).
        var control = parameters.IsVersion40
            ? new ControlCharacterSink(sink, reject: !html && !IsXml11(parameters))
            : null;
        var inner = control is null ? sink : control;
        var indenting =
            parameters.Indent && !html
                ? new IndentingXmlSink(inner, parameters.SuppressIndentation, parameters.IndentUnit)
                : null;
        var target = new HtmlMarkupSink(indenting is null ? inner : indenting, !html, parameters, limits);
        var previous = false;
        var none = new StringBuilder();
        for (var i = 0; i < items.Count; i++)
        {
            Write(items[i], parameters, target, none, ref previous, limits, 1);
        }

        indenting?.Flush();
        var layout = sink.ToString()!;
        if (indenting is not null && parameters.IndentAttributes)
        {
            layout = IndentationText.BreakAttributes(layout, parameters.IndentUnit);
        }

        var markup = SerializationEncoding.ApplyToMarkup(layout, parameters, Placeholders(parameters));
        if (parameters.CharacterMap is { } restored)
        {
            markup = restored.Restore(markup);
        }

        if (control is not null)
        {
            markup = control.Restore(markup);
        }

        var prolog = parameters.OmitDeclaration || html ? string.Empty : Declaration(parameters);
        return prolog + MarkupDoctype(in items, parameters, html, markup) + markup;
    }

    private static string SerializeXml(in XdmSequence items, SerializationParameters parameters, XPathLimits limits)
    {
        var output = new CharBuffer();
        using var writer = new XmlWriter(output, new SpanInterningNameTable(MaxDistinctNames));
        var builder = new StringBuilder();
        var wrapper = writer.Names.Intern(string.Empty, Wrapper, string.Empty);
        var declaration = new XmlDeclaration(string.Empty, string.Empty, null);
        writer.StartDocument(in declaration);
        if (parameters.UndeclarePrefixes)
        {
            writer.UseXml11Rules();
        }

        writer.StartElement(wrapper, default);
        writer.EndAttributes();

        // XPath 4.0 strings may hold control characters: XML 1.0 rejects them, XML 1.1 writes them as references (#3470).
        var control = parameters.IsVersion40
            ? new ControlCharacterSink(writer, reject: !IsXml11(parameters), carriageReturn: true)
            : null;
        var inner = control is null ? (IXmlSink)writer : control;
        var indenting = parameters.Indent
            ? new IndentingXmlSink(inner, parameters.SuppressIndentation, parameters.IndentUnit)
            : null;
        var target = indenting is null ? inner : indenting;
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
        var layout = output.ToString();
        if (indenting is not null && parameters.IndentAttributes && layout.Length > 7)
        {
            // The first element follows the wrapper start tag "<w>"; the layout looks at the lines of the body only.
            layout =
                "<w>"
                + IndentationText.BreakAttributes(layout.Substring(3, layout.Length - 7), parameters.IndentUnit)
                + "</w>";
        }

        var written = SerializationEncoding.ApplyToMarkup(layout, parameters, Placeholders(parameters));
        if (parameters.CharacterMap is { } restored)
        {
            written = restored.Restore(written);
        }

        if (control is not null)
        {
            written = control.Restore(written);
        }

        // The writer emits no declaration here, so the result is "<w>...</w>" or "<w/>"; strip the wrapper by length.
        var body = written.Equals("<w/>", StringComparison.Ordinal)
            ? string.Empty
            : written.Substring(3, written.Length - 7);
        var prolog = parameters.OmitDeclaration ? string.Empty : Declaration(parameters);
        return prolog + Doctype(in items, parameters, body) + body;
    }

    // The placeholders of the character map stand for replacement strings that are written as they are.
    private static Func<char, bool>? Placeholders(SerializationParameters parameters) =>
        parameters.CharacterMap is null ? null : static c => c >= '\uE000' && c <= '\uF8FF';

    private static bool IsXml11(SerializationParameters parameters) =>
        string.Equals(parameters.Version, "1.1", StringComparison.Ordinal);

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

        var name = RootName(body);

        var identifiers = parameters.DoctypePublic is { } publicId
            ? " PUBLIC " + Quote(publicId) + " " + Quote(system)
            : " SYSTEM " + Quote(system);
        return new StringBuilder("<!DOCTYPE ").Append(name).Append(identifiers).Append('>').ToString();
    }

    // The document type declaration of the html and xhtml methods (Serialization 3.1, 6.1 and 7.1), written when the result is one element:
    // from the doctype parameters (the name is html for the html method, the root element otherwise; the xhtml method needs the
    // system identifier, the html method takes a public identifier alone), else <!DOCTYPE html> for an html root element of HTML 5.
    private static string MarkupDoctype(
        in XdmSequence items,
        SerializationParameters parameters,
        bool html,
        string body
    )
    {
        if (!HasSingleElement(in items))
        {
            return string.Empty;
        }

        var root = RootName(body);
        if (parameters.DoctypeSystem is null && parameters.DoctypePublic is null)
        {
            var local = root.Substring(root.AsSpan().LastIndexOf(':') + 1);
            return parameters.Html5 && string.Equals(local, "html", StringComparison.OrdinalIgnoreCase)
                ? "<!DOCTYPE html>"
                : string.Empty;
        }

        if (parameters.DoctypeSystem is null && !html)
        {
            return string.Empty;
        }

        var identifiers = (parameters.DoctypePublic, parameters.DoctypeSystem) switch
        {
            ({ } publicId, { } system) => " PUBLIC " + Quote(publicId) + " " + Quote(system),
            ({ } publicId, null) => " PUBLIC " + Quote(publicId),
            (_, { } system) => " SYSTEM " + Quote(system),
            _ => string.Empty,
        };
        return "<!DOCTYPE " + (html ? "html" : root) + identifiers + ">";
    }

    // The name of the root element in the serialized markup: the first start tag that follows any comments and processing instructions.
    private static string RootName(string body)
    {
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

        return body.Substring(start, end - start);
    }

    private static string Quote(string value) =>
        value.AsSpan().IndexOf('"') >= 0 ? "'" + value + "'" : "\"" + value + "\"";

    private static bool HasSingleElement(in XdmSequence items)
    {
        if (items.Count != 1 || !items[0].TryGetNode(out var node))
        {
            return false;
        }

        if (node.Kind == XdmNodeKind.Element)
        {
            return true;
        }

        if (node.Kind != XdmNodeKind.Document)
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
        if (item.IsJNode)
        {
            // Decision 5 of #3011: SENR0001 under the XML and text methods.
            throw SerializeErrors.NotSerializable();
        }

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
            if (node.Kind == XdmNodeKind.Namespace)
            {
                throw SerializeErrors.NotSerializable();
            }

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
                Pump(child, parameters, writer);
            }
        }
        else
        {
            Pump(node, parameters, writer);
        }
    }

    private static void Pump(XmlNode node, SerializationParameters parameters, IXmlSink writer)
    {
        if (parameters.UndeclarePrefixes && parameters.Method != SerializationMethod.Html)
        {
            XmlTreePump.PumpUndeclaringPrefixes(node, writer);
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
