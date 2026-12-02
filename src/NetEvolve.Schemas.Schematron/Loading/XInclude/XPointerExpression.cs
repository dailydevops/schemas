namespace NetEvolve.Schemas.Schematron.Loading.XInclude;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A parsed <c>xpointer</c> attribute of <c>xi:include</c>: the shorthand pointer, the <c>element()</c> scheme, the <c>xmlns()</c>
/// scheme and the <c>xpointer()</c> scheme of the XPointer Framework (XPointer Framework, element() and xmlns() Scheme
/// Recommendations, and the xpointer() Scheme working draft).
/// </summary>
/// <remarks>
/// <para>
/// The parts are evaluated left to right and the first one that addresses a node wins. A part of another scheme is skipped,
/// which is the framework rule for a scheme the processor does not know; a pointer that addresses nothing is a resource error. An element is addressed by a shorthand pointer or the <c>NCName</c> of an
/// <c>element()</c> part through an <c>xml:id</c> attribute or an attribute the tree types as <c>ID</c>. A resource with a document type declaration
/// is read without its external entities; the declaration facts of its attributes (type and specified flag) travel with the merged tree, so
/// an attribute that the DTD declares as <c>ID</c> is an ID as well (XML-16). An <c>xmlns()</c> part binds a prefix
/// for the <c>xpointer()</c> parts after it. An <c>xpointer()</c> part is an XPath expression that is evaluated with the document
/// node as the context item and addresses the location set of its result.
/// </para>
/// <para>
/// Limitations: an <c>xpointer()</c> expression is XPath 2.0 in its XPath 1.0 compatibility mode, so points, ranges and the functions of the
/// scheme that XPath does not have (<c>here()</c>, <c>origin()</c>, <c>string-range()</c> and others) are not available and make the
/// pointer a resource error; a result that holds an attribute, a namespace node or a non-node addresses nothing; a name is checked with the
/// character classes of <see cref="char"/> instead of the production of XML 1.0 Names.
/// </para>
/// </remarks>
internal sealed class XPointerExpression
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    private readonly List<Part> _parts = [];

    private XPointerExpression() { }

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

        var namespaces = new List<(string Prefix, string Uri)>();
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
                error = $"The data of the '{scheme}' part is not balanced or has an invalid escape.";
                return false;
            }

            if (string.Equals(scheme, "xmlns", StringComparison.Ordinal))
            {
                if (!TryParseNamespace(data, out var binding))
                {
                    error = $"The data '{data}' of the xmlns() part is not valid xmlns() scheme data.";
                    return false;
                }

                namespaces.Add(binding);
            }
            else if (string.Equals(scheme, "xpointer", StringComparison.Ordinal))
            {
                if (!TryCompileQuery(data, namespaces, out var query, out var reason))
                {
                    error = $"The expression '{data}' of the xpointer() part is not valid: {reason}";
                    return false;
                }

                result._parts.Add(new Part(null, null, query));
            }
            else if (string.Equals(scheme, "element", StringComparison.Ordinal))
            {
                if (!TryParseElement(data, out var part))
                {
                    error = $"The data '{data}' of the element() part is not valid element() scheme data.";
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

    /// <summary>Selects the nodes the first evaluable part addresses.</summary>
    /// <param name="document">The document node of the resource.</param>
    /// <param name="cancellationToken">The token that ends the evaluation of an <c>xpointer()</c> part.</param>
    /// <param name="selected">The selected nodes in document order; a shorthand or <c>element()</c> part selects one element.</param>
    /// <returns><see langword="true"/> when a part addressed at least one node.</returns>
    internal bool TryEvaluate(XmlNode document, CancellationToken cancellationToken, out List<XmlNode> selected)
    {
        cancellationToken.ThrowIfCancellationRequested();
        selected = [];
        foreach (var part in _parts)
        {
            if (part.Query is not null)
            {
                if (TryEvaluateQuery(part.Query, document, selected, cancellationToken))
                {
                    return true;
                }

                continue;
            }

            var node = part.Id is null ? document : FindId(document, part.Id);
            foreach (var step in part.Path ?? [])
            {
                node = node.IsEmpty ? node : NthElement(node, step);
            }

            if (!node.IsEmpty)
            {
                selected.Add(node);
                return true;
            }
        }

        return false;
    }

    // XPointer xmlns() Scheme: XmlnsSchemeData ::= NCName S? '=' S? NamespaceName
    private static bool TryParseNamespace(string data, out (string Prefix, string Uri) binding)
    {
        binding = default;
        var equals = data.AsSpan().IndexOf('=');
        if (equals < 0)
        {
            return false;
        }

        var prefix = data.Substring(0, equals).Trim(' ', '\t', '\r', '\n');
        var uri = data.Substring(equals + 1).Trim(' ', '\t', '\r', '\n');
        if (!IsNcName(prefix) || uri.Length == 0)
        {
            return false;
        }

        binding = (prefix, uri);
        return true;
    }

    private static bool TryCompileQuery(
        string data,
        List<(string Prefix, string Uri)> namespaces,
        out XPathExpression? query,
        out string reason
    )
    {
        var context = new XPathStaticContext.Builder().WithXPath10Compatibility(true);
        foreach (var (prefix, uri) in namespaces)
        {
            _ = context.WithNamespace(prefix, uri);
        }

        var compiled = XPathExpression.TryCompile(data, context.Build());
        query = compiled.Expression;
        reason = compiled.Success ? string.Empty : compiled.Diagnostic.Message;
        return compiled.Success;
    }

    // XInclude 4.2.2: a location set of elements, comments, processing instructions, text and document nodes is included; an
    // attribute or namespace node, or an item that is no node, makes the part address nothing.
    private static bool TryEvaluateQuery(
        XPathExpression query,
        XmlNode document,
        List<XmlNode> selected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var context = new XPathEvaluationContext { CancellationToken = cancellationToken };
        context.SetContextItem(XdmItem.FromNode(new XPathNode(document)));
        var result = query.TryEvaluate(context);
        if (result.Status != XPathEvaluationStatus.Ok)
        {
            return false;
        }

        foreach (var item in result.Value)
        {
            if (!item.TryGetNode(out var node) || node.Node.Kind is XmlNodeKind.Attribute or XmlNodeKind.Namespace)
            {
                selected.Clear();
                return false;
            }

            selected.Add(node.Node);
        }

        return selected.Count > 0;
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

    internal static XmlNode FindId(XmlNode document, string id, bool plainId = false)
    {
        var node = document.FirstChild;
        while (!node.IsEmpty)
        {
            if (node.Kind == XmlNodeKind.Element)
            {
                if (HasId(node, id, plainId))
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

    private static bool HasId(XmlNode element, string id, bool plainId)
    {
        var names = element.Tree!.Names;
        for (var a = element.FirstAttribute; !a.IsEmpty; a = a.NextAttribute)
        {
            if (
                (a.AttributeType == DtdAttributeType.Id || IsXmlId(a, names) || (plainId && IsPlainId(a, names)))
                && string.Equals(a.StringValue, id, StringComparison.Ordinal)
            )
            {
                return true;
            }
        }

        return false;
    }

    // The unqualified id attribute of the Schematron elements, typed xsd:ID by the grammar.
    private static bool IsPlainId(XmlNode attribute, XmlNameTable names) =>
        attribute.Name.NamespaceUri.IsEmpty
        && string.Equals(names.GetString(attribute.Name.Local), "id", StringComparison.Ordinal);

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
        internal Part(string? id, int[]? path, XPathExpression? query = null)
        {
            Id = id;
            Path = path;
            Query = query;
        }

        internal XPathExpression? Query { get; }

        internal string? Id { get; }

        internal int[]? Path { get; }
    }
}
