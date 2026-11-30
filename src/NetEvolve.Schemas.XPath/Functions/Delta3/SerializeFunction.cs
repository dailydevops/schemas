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
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:serialize</c> (Functions and Operators 3.1, 14.8 and XSLT and XQuery Serialization 3.1): the sequence normalized (arrays
/// flattened, a document node replaced by its children, adjacent atomic values separated by one space) and written with the xml or
/// the text method. The parameters come from a map or from an <c>output:serialization-parameters</c> element.
/// </summary>
/// <remarks>
/// Limitation: the methods json, adaptive, html, and xhtml are SESU0013; of the parameters only <c>method</c> and
/// <c>omit-xml-declaration</c> take effect (the default of the latter is yes, as for the function), every other one is read and
/// ignored, so the output is never indented and never escapes through a character map. Features beyond the two methods are tracked
/// in their own issues; the QT3 exclusions for fn-serialize stay until they land.
/// </remarks>
internal sealed class SerializeFunction : Delta3Function
{
    private const string OutputNamespace = "http://www.w3.org/2010/xslt-xquery-serialization";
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
        var (text, omitDeclaration) =
            invocation.Arguments.Length > 1 ? ReadParameters(invocation.Arguments[1]) : (false, true);
        var items = invocation.Arguments[0];
        var output = new CharBuffer();
        using var writer = new XmlWriter(output, new SpanInterningNameTable(MaxDistinctNames));
        var builder = new StringBuilder();
        var wrapper = writer.Names.Intern(string.Empty, Wrapper, string.Empty);
        if (!text)
        {
            var declaration = new XmlDeclaration(string.Empty, string.Empty, null);
            writer.StartDocument(in declaration);
            writer.StartElement(wrapper, default);
            writer.EndAttributes();
        }

        var previousAtomic = false;
        for (var i = 0; i < items.Count; i++)
        {
            Write(items[i], text, writer, builder, ref previousAtomic);
        }

        if (text)
        {
            invocation.Result = XdmSequence.Create(XdmItem.FromString(builder.ToString()));
            return XPathEvaluationStatus.Ok;
        }

        writer.EndElement(wrapper);
        writer.EndDocument();
        var markup = output.ToString();
        // The writer emits no declaration here, so the result is "<w>...</w>" or "<w/>"; strip the wrapper by length.
        var body = markup.Equals("<w/>", StringComparison.Ordinal)
            ? string.Empty
            : markup.Substring(3, markup.Length - 7);
        if (!omitDeclaration)
        {
            body = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" + body;
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromString(body));
        return XPathEvaluationStatus.Ok;
    }

    private static XPathParameterType[] Declared(bool withParameters) =>
        withParameters ? [Items, new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)] : [Items];

    private static void Write(
        in XdmItem item,
        bool text,
        XmlWriter writer,
        StringBuilder builder,
        ref bool previousAtomic
    )
    {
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
                    Write(values[j], text, writer, builder, ref previousAtomic);
                }
            }

            return;
        }

        if (item.TryGetNode(out var node))
        {
            previousAtomic = false;
            WriteNode(node.Node, text, writer, builder);
            return;
        }

        var value = StringFunction.OfAtomic(in item);
        if (previousAtomic)
        {
            Append(" ", text, writer, builder);
        }

        previousAtomic = true;
        Append(value, text, writer, builder);
    }

    private static void Append(string value, bool text, XmlWriter writer, StringBuilder builder)
    {
        if (text)
        {
            _ = builder.Append(value);
        }
        else
        {
            writer.Text(value, XmlTextKind.Text);
        }
    }

    private static void WriteNode(XmlNode node, bool text, XmlWriter writer, StringBuilder builder)
    {
        if (node.Kind is XmlNodeKind.Attribute or XmlNodeKind.Namespace)
        {
            throw SerializeErrors.NotSerializable();
        }

        if (text)
        {
            _ = builder.Append(node.StringValue);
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

    // The method is text or xml; the second value is omit-xml-declaration.
    private static (bool Text, bool OmitDeclaration) ReadParameters(in XdmSequence argument)
    {
        var text = false;
        var omit = true;
        if (argument.IsEmpty)
        {
            return (text, omit);
        }

        if (XdmMap.TryRead(in argument, out var map))
        {
            foreach (var entry in map!.Entries())
            {
                if (!entry.Key.TryGetString(out var key))
                {
                    throw SerializeErrors.InvalidParameter();
                }

                if (entry.Value.Count != 1)
                {
                    continue;
                }

                var value = entry.Value[0];
                _ = value.TryGetString(out var asString);
                Apply(key!, asString, value.TryGetBoolean(out var asBoolean) ? asBoolean : null, ref text, ref omit);
            }

            return (text, omit);
        }

        if (
            argument.Count == 1
            && argument[0].TryGetNode(out var root)
            && root.Kind == XdmNodeKind.Element
            && IsOutput(root, "serialization-parameters")
        )
        {
            for (var child = root.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
            {
                if (child.Kind != XdmNodeKind.Element || !IsOutput(child, null))
                {
                    continue;
                }

                var attribute = child.FirstAttribute();
                while (!attribute.IsEmpty() && child.Tree!.Names.GetString(attribute.Name().Local) != "value")
                {
                    attribute = attribute.NextAttribute();
                }

                var name = child.Tree!.Names.GetString(child.Name().Local);
                if (attribute.IsEmpty())
                {
                    // Parameters such as use-character-maps carry content instead of a value; only the two we read need one.
                    if (name is "method" or "omit-xml-declaration")
                    {
                        throw SerializeErrors.InvalidParameter();
                    }

                    continue;
                }

                var raw = attribute.StringValue();
                Apply(name, raw, ParseBoolean(raw), ref text, ref omit);
            }

            return (text, omit);
        }

        throw SerializeErrors.InvalidParameter();
    }

    private static bool? ParseBoolean(string raw) =>
        raw switch
        {
            "yes" or "true" or "1" => true,
            "no" or "false" or "0" => false,
            _ => null,
        };

    private static bool IsOutput(in XPathNode node, string? local) =>
        node.Tree!.Names.GetString(node.Name().NamespaceUri) == OutputNamespace
        && (local is null || node.Tree.Names.GetString(node.Name().Local) == local);

    private static void Apply(string key, string? asString, bool? asBoolean, ref bool text, ref bool omit)
    {
        switch (key)
        {
            case "method":
                text = asString switch
                {
                    "xml" => false,
                    "text" => true,
                    null => throw SerializeErrors.InvalidParameter(),
                    _ => throw SerializeErrors.UnsupportedMethod(),
                };
                break;
            case "omit-xml-declaration":
                omit = asBoolean ?? throw SerializeErrors.InvalidParameter();
                break;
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
