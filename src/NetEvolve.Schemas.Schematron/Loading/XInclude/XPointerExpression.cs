namespace NetEvolve.Schemas.Schematron.Loading.XInclude;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;

/// <summary>
/// A parsed <c>xpointer</c> attribute of <c>xi:include</c>: the shorthand pointer and the <c>element()</c> scheme of the XPointer
/// Framework (XPointer Framework and XPointer element() Scheme, W3C Recommendations).
/// </summary>
/// <remarks>
/// <para>
/// The parts are evaluated left to right and the first one that addresses an element wins. A part of another scheme is skipped,
/// which is the framework rule for a scheme the processor does not know; a pointer with only unknown schemes addresses nothing, and one with only unsupported known schemes is unsupported
/// (<see cref="HasSupportedPart"/>). An element is addressed by a shorthand pointer or the <c>NCName</c> of an
/// <c>element()</c> part through an <c>xml:id</c> attribute or an attribute the tree types as <c>ID</c>. A resource with a document type declaration
/// is refused when it is read, so in practice only <c>xml:id</c> applies (DTD ID typing, XML-16).
/// </para>
/// <para>
/// Limitations: the <c>xmlns()</c> scheme and the <c>xpointer()</c> scheme are known but not supported (#1652), so a pointer with only such parts is unsupported; a name is checked with the
/// character classes of <see cref="char"/> instead of the production of XML 1.0 Names.
/// </para>
/// </remarks>
internal sealed class XPointerExpression
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    private readonly List<Part> _parts = [];
    private bool _hasKnownUnsupported;

    private XPointerExpression() { }

    /// <summary>
    /// Gets a value indicating whether the pointer cannot be evaluated: it has a part of the <c>xpointer()</c> or the <c>xmlns()</c> scheme,
    /// which are known but not supported, and no shorthand pointer or <c>element()</c> part. A pointer of unknown schemes only is evaluable
    /// and addresses nothing, which the framework makes a resource error.
    /// </summary>
    internal bool HasSupportedPart => _parts.Count > 0 || !_hasKnownUnsupported;

    /// <summary>Parses the value of an <c>xpointer</c> attribute.</summary>
    /// <param name="text">The attribute value.</param>
    /// <param name="expression">The parsed pointer, or <see langword="null"/> on a syntax error.</param>
    /// <param name="error">The reason of a syntax error.</param>
    /// <returns><see langword="true"/> when the pointer is well formed.</returns>
    internal static bool TryParse(string text, out XPointerExpression? expression, out string error)
    {
        ArgumentNullException.ThrowIfNull(text);

        expression = null;
        error = string.Empty;
        var s = text.Trim(' ', '\t', '\r', '\n');
        var result = new XPointerExpression();
        if (IsNcName(s))
        {
            result._parts.Add(new Part(s, null));
            expression = result;
            return true;
        }

        var i = 0;
        while (i < s.Length)
        {
            var start = i;
            while (i < s.Length && (IsNameChar(s[i]) || s[i] == ':'))
            {
                i++;
            }

            if (i == s.Length || s[i] != '(' || !IsNameStart(s[start]))
            {
                error = "The pointer is neither a shorthand pointer nor a sequence of scheme-based parts.";
                return false;
            }

            var scheme = s.Substring(start, i - start);
            if (!TryReadData(s, ref i, out var data))
            {
                error = "The data of the '" + scheme + "' part is not balanced or has an invalid escape.";
                return false;
            }

            if (scheme is "xpointer" or "xmlns")
            {
                result._hasKnownUnsupported = true;
            }
            else if (string.Equals(scheme, "element", StringComparison.Ordinal))
            {
                if (!TryParseElement(data, out var part))
                {
                    error = "The data '" + data + "' of the element() part is not valid element() scheme data.";
                    return false;
                }

                result._parts.Add(part);
            }

            while (i < s.Length && s[i] is ' ' or '\t' or '\r' or '\n')
            {
                i++;
            }
        }

        if (s.Length == 0)
        {
            error = "The pointer is empty.";
            return false;
        }

        expression = result;
        return true;
    }

    /// <summary>Selects the element the first evaluable part addresses.</summary>
    /// <param name="document">The document node of the resource.</param>
    /// <param name="selected">The element, empty when no part addresses one.</param>
    /// <returns><see langword="true"/> when an element was selected.</returns>
    internal bool TryEvaluate(XmlNode document, out XmlNode selected)
    {
        foreach (var part in _parts)
        {
            var node = part.Id is null ? document : FindId(document, part.Id);
            foreach (var step in part.Path ?? [])
            {
                node = node.IsEmpty ? node : NthElement(node, step);
            }

            if (!node.IsEmpty)
            {
                selected = node;
                return true;
            }
        }

        selected = default;
        return false;
    }

    private static XmlNode NthElement(XmlNode parent, int position)
    {
        var count = 0;
        for (var child = parent.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element && ++count == position)
            {
                return child;
            }
        }

        return default;
    }

    private static XmlNode FindId(XmlNode document, string id)
    {
        var node = document.FirstChild;
        while (!node.IsEmpty)
        {
            if (node.Kind == XmlNodeKind.Element)
            {
                if (HasId(node, id))
                {
                    return node;
                }

                if (!node.FirstChild.IsEmpty)
                {
                    node = node.FirstChild;
                    continue;
                }
            }

            while (node.NextSibling.IsEmpty)
            {
                node = node.Parent;
                if (node.IsEmpty || node.Kind == XmlNodeKind.Document)
                {
                    return default;
                }
            }

            node = node.NextSibling;
        }

        return default;
    }

    private static bool HasId(XmlNode element, string id)
    {
        var names = element.Tree!.Names;
        for (var a = element.FirstAttribute; !a.IsEmpty; a = a.NextAttribute)
        {
            if (
                (a.AttributeType == DtdAttributeType.Id || IsXmlId(a, names))
                && string.Equals(a.StringValue, id, StringComparison.Ordinal)
            )
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsXmlId(XmlNode attribute, XmlNameTable names) =>
        !attribute.Name.NamespaceUri.IsEmpty
        && string.Equals(names.GetString(attribute.Name.Local), "id", StringComparison.Ordinal)
        && string.Equals(names.GetString(attribute.Name.NamespaceUri), XmlNamespace, StringComparison.Ordinal);

    // The scheme data between the parentheses: they nest, and the circumflex escapes a parenthesis or itself. The position
    // starts at the opening parenthesis and ends after the closing one.
    private static bool TryReadData(string s, ref int i, out string data)
    {
        var builder = new StringBuilder();
        var depth = 0;
        for (; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '^')
            {
                if (i + 1 >= s.Length || s[i + 1] is not ('^' or '(' or ')'))
                {
                    break;
                }

                _ = builder.Append(s[++i]);
                continue;
            }

            if (c == '(' && ++depth == 1)
            {
                continue;
            }

            if (c == ')' && --depth == 0)
            {
                i++;
                data = builder.ToString();
                return true;
            }

            _ = builder.Append(c);
        }

        data = string.Empty;
        return false;
    }

    // ElementSchemeData ::= (NCName ChildSequence?) | ChildSequence; ChildSequence ::= ('/' [1-9] [0-9]*)+
    private static bool TryParseElement(string data, out Part part)
    {
        part = default;
        var slash = data.AsSpan().IndexOf('/');
        var name = slash < 0 ? data : data.Substring(0, slash);
        if (name.Length > 0 && !IsNcName(name))
        {
            return false;
        }

        var steps = new List<int>();
        var i = slash < 0 ? data.Length : slash;
        while (i < data.Length)
        {
            var start = ++i;
            while (i < data.Length && data[i] != '/')
            {
                i++;
            }

            if (i == start || data[start] == '0' || !TryParsePosition(data, start, i, out var position))
            {
                return false;
            }

            steps.Add(position);
        }

        if (name.Length == 0 && steps.Count == 0)
        {
            return false;
        }

        part = new Part(name.Length == 0 ? null : name, [.. steps]);
        return true;
    }

    private static bool TryParsePosition(string data, int start, int end, out int position)
    {
        position = 0;
        for (var i = start; i < end; i++)
        {
            if (data[i] is < '0' or > '9' || position > (int.MaxValue - 9) / 10)
            {
                return false;
            }

            position = (position * 10) + (data[i] - '0');
        }

        return true;
    }

    private static bool IsNameStart(char c) => char.IsLetter(c) || c == '_';

    private static bool IsNameChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '-' or '.';

    private static bool IsNcName(string s)
    {
        if (s.Length == 0 || !IsNameStart(s[0]))
        {
            return false;
        }

        foreach (var c in s)
        {
            if (!IsNameChar(c))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>One part: an ID and a child sequence (<see cref="Path"/> is <see langword="null"/> for a shorthand pointer).</summary>
    private readonly struct Part
    {
        internal Part(string? id, int[]? path)
        {
            Id = id;
            Path = path;
        }

        internal string? Id { get; }

        internal int[]? Path { get; }
    }
}
