namespace NetEvolve.Schemas.XPath.Functions.Json;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Floating;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Writes the XML representation of JSON (Functions and Operators 3.1, 17.1) as JSON text, for <c>fn:xml-to-json</c>. The elements are
/// <c>map</c>, <c>array</c>, <see cref="string"/>, <c>number</c>, <c>boolean</c>, and <see langword="null"/> in the namespace of the functions; a child of a
/// <c>map</c> carries its key in the <c>key</c> attribute. Comments and processing instructions are ignored, and so is white space
/// where no text is allowed.
/// </summary>
/// <remarks>Limitation: the input is checked structurally and not against the schema of the specification, so a document that the schema accepts and this check rejects does not exist, but this check is looser about a <c>key</c> outside a map.</remarks>
internal readonly struct XmlToJsonWriter
{
    private static readonly SourceSpan NoLocation = new(-1, 0);

    private readonly StringBuilder _json;
    private readonly bool _indent;
    private readonly XPathEvaluationContext _context;
    private readonly XmlNameTable _names;

    private XmlToJsonWriter(bool indent, XPathEvaluationContext context, XmlNameTable names)
    {
        _json = new StringBuilder();
        _indent = indent;
        _context = context;
        _names = names;
    }

    /// <summary>Writes the JSON text of a node.</summary>
    /// <param name="node">An element or a document node with one element child.</param>
    /// <param name="indent">Whether the text is indented.</param>
    /// <param name="context">The evaluation context, for the recursion limit.</param>
    /// <returns>The JSON text.</returns>
    /// <exception cref="XPathException">The node is no XML representation of JSON (FOJS0006), or an escaped string is invalid (FOJS0007).</exception>
    internal static string Write(in XPathNode node, bool indent, XPathEvaluationContext context)
    {
        var writer = new XmlToJsonWriter(indent, context, node.Tree!.Names);
        var root = node.Node;
        if (root.Kind == XmlNodeKind.Document)
        {
            var element = default(XmlNode);
            for (var child = root.FirstChild; !child.IsEmpty; child = child.NextSibling)
            {
                if (child.Kind == XmlNodeKind.Element && element.IsEmpty)
                {
                    element = child;
                }
                else if (!IsIgnorable(child, allowText: true))
                {
                    throw Invalid();
                }
            }

            root = element;
        }

        if (root.IsEmpty || root.Kind != XmlNodeKind.Element)
        {
            throw Invalid();
        }

        writer.Element(root, 1, 0);
        return writer._json.ToString();
    }

    private static XPathException Invalid() => XPathErrors.Exception(XPathErrorCodes.FOJS0006);

    private static bool IsIgnorable(XmlNode node, bool allowText) =>
        node.Kind is XmlNodeKind.Comment or XmlNodeKind.ProcessingInstruction
        || (allowText && node.Kind == XmlNodeKind.Text && string.IsNullOrWhiteSpace(node.StringValue));

    private void Element(XmlNode element, int depth, int level)
    {
        _context.Limits.ThrowIfTooDeep(depth, NoLocation);
        var name = element.Name;
        if (_names.GetString(name.NamespaceUri) != JsonXml.Namespace)
        {
            throw Invalid();
        }

        var local = _names.GetString(name.Local);
        switch (local)
        {
            case "map":
                _ = CheckAttributes(element, stringElement: false);
                Map(element, depth, level);
                break;
            case "array":
                _ = CheckAttributes(element, stringElement: false);
                Array(element, depth, level);
                break;
            case "string":
                String(element, CheckAttributes(element, stringElement: true));
                break;
            case "number":
                _ = CheckAttributes(element, stringElement: false);
                Number(element);
                break;
            case "boolean":
                _ = CheckAttributes(element, stringElement: false);
                Boolean(element);
                break;
            case "null":
                _ = CheckAttributes(element, stringElement: false);
                if (!string.IsNullOrWhiteSpace(Content(element, allowElements: false)))
                {
                    throw Invalid();
                }

                _ = _json.Append("null");
                break;
            default:
                throw Invalid();
        }
    }

    // Only key, escaped, and escaped-key may appear without a namespace; escaped is for strings only. Returns whether escaped is true.
    private bool CheckAttributes(XmlNode element, bool stringElement)
    {
        var escaped = false;
        for (var attribute = element.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var name = attribute.Name;
            if (_names.GetString(name.NamespaceUri).Length != 0)
            {
                continue;
            }

            switch (_names.GetString(name.Local))
            {
                case "key" or "escaped-key":
                    break;
                case "escaped" when stringElement:
                    escaped = Flag(attribute.StringValue);
                    break;
                default:
                    throw Invalid();
            }
        }

        return escaped;
    }

    private static bool Flag(string value) =>
        value.Trim() switch
        {
            "true" or "1" => true,
            "false" or "0" => false,
            _ => throw Invalid(),
        };

    // The concatenated text of an element; a child element is allowed for neither, white space only for the structured elements.
    private static string Content(XmlNode element, bool allowElements)
    {
        StringBuilder? text = null;
        var only = string.Empty;
        for (var child = element.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text)
            {
                if (text is null && only.Length == 0)
                {
                    only = child.StringValue;
                }
                else
                {
                    text ??= new StringBuilder(only);
                    _ = text.Append(child.StringValue);
                }
            }
            else if (!IsIgnorable(child, allowText: false) && !allowElements)
            {
                throw Invalid();
            }
        }

        return text?.ToString() ?? only;
    }

    private void String(XmlNode element, bool escaped) => WriteString(Content(element, allowElements: false), escaped);

    private void WriteString(string text, bool escaped)
    {
        _ = _json.Append('"');
        if (escaped)
        {
            EscapedBody(text);
        }
        else
        {
            Escape(text);
        }

        _ = _json.Append('"');
    }

    private void Escape(string text)
    {
        foreach (var c in text)
        {
            if (c == '\\')
            {
                _ = _json.Append("\\\\");
            }
            else
            {
                AppendEscaped(c);
            }
        }
    }

    private void AppendEscaped(char c) =>
        _ = c switch
        {
            '"' => _json.Append("\\\""),
            '/' => _json.Append("\\/"),
            '\b' => _json.Append("\\b"),
            '\f' => _json.Append("\\f"),
            '\n' => _json.Append("\\n"),
            '\r' => _json.Append("\\r"),
            '\t' => _json.Append("\\t"),
            < ' ' or (>= '\u007F' and <= '\u009F') => _json
                .Append("\\u")
                .Append(((int)c).ToString("X4", CultureInfo.InvariantCulture)),
            _ => _json.Append(c),
        };

    // A string that is marked as escaped (17.5.4): a valid escape sequence is copied unchanged, an invalid one is FOJS0007, and a bare quotation mark, solidus, or control character is escaped.
    private void EscapedBody(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c != '\\')
            {
                AppendEscaped(c);
                continue;
            }

            if (++i >= text.Length)
            {
                throw Bad();
            }

            var length = 2;
            if (text[i] == 'u')
            {
                if (i + 4 >= text.Length || !IsHex(text, i + 1))
                {
                    throw Bad();
                }

                length = 6;
            }
            else if (text[i] is not ('"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't'))
            {
                throw Bad();
            }

            _ = _json.Append(text, i - 1, length);
            i += length - 2;
        }

        static XPathException Bad() => XPathErrors.Exception(XPathErrorCodes.FOJS0007);
    }

    private static bool IsHex(string text, int start)
    {
        for (var i = start; i < start + 4; i++)
        {
            if (text[i] is not ((>= '0' and <= '9') or (>= 'a' and <= 'f') or (>= 'A' and <= 'F')))
            {
                return false;
            }
        }

        return true;
    }

    private void Number(XmlNode element)
    {
        var text = Content(element, allowElements: false).Trim();
        var parsed = XsdFloatingPoint.ParseDouble(text.AsSpan(), XsdVersion.V10);
        var value = parsed.Value;
        if (
            !parsed.Success
            || double.IsNaN(value)
            || double.IsInfinity(value)
            || char.IsLetter(text[0])
            || char.IsLetter(text[text.Length - 1])
        )
        {
            throw Invalid();
        }

        _ = _json.Append(NumberText.FormatFloating(value, single: false));
    }

    private void Boolean(XmlNode element) =>
        _ = _json.Append(Flag(Content(element, allowElements: false)) ? "true" : "false");

    private void Array(XmlNode element, int depth, int level)
    {
        _ = _json.Append('[');
        var first = true;
        foreach (var child in Members(element))
        {
            _ = first ? _json : _json.Append(',');
            first = false;
            NewLine(level + 1);
            Element(child, depth + 1, level + 1);
        }

        if (!first)
        {
            NewLine(level);
        }

        _ = _json.Append(']');
    }

    private void Map(XmlNode element, int depth, int level)
    {
        _ = _json.Append('{');
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var first = true;
        foreach (var child in Members(element))
        {
            var (key, escapedKey) = KeyOf(child);
            if (!keys.Add(key))
            {
                throw Invalid();
            }

            _ = first ? _json : _json.Append(',');
            first = false;
            NewLine(level + 1);
            WriteString(key, escapedKey);
            _ = _json.Append(_indent ? ": " : ":");
            Element(child, depth + 1, level + 1);
        }

        if (!first)
        {
            NewLine(level);
        }

        _ = _json.Append('}');
    }

    // The child elements of a map or an array; anything but white space, comments, and processing instructions around them is invalid.
    private static List<XmlNode> Members(XmlNode element)
    {
        var members = new List<XmlNode>();
        for (var child = element.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element)
            {
                members.Add(child);
            }
            else if (!IsIgnorable(child, allowText: true))
            {
                throw Invalid();
            }
        }

        return members;
    }

    private (string Key, bool Escaped) KeyOf(XmlNode element)
    {
        string? key = null;
        var escaped = false;
        for (var attribute = element.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var name = attribute.Name;
            if (_names.GetString(name.NamespaceUri).Length != 0)
            {
                continue;
            }

            switch (_names.GetString(name.Local))
            {
                case "key":
                    key = attribute.StringValue;
                    break;
                case "escaped-key":
                    escaped = Flag(attribute.StringValue);
                    break;
            }
        }

        return (key ?? throw Invalid(), escaped);
    }

    private void NewLine(int level)
    {
        if (_indent)
        {
            _ = _json.Append('\n').Append(' ', level * 2);
        }
    }
}
