namespace NetEvolve.Schemas.XPath.Functions.Html;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>
/// Writes the intermediate tree as an XML document, which the XML loader turns into the XDM tree: the "coercing an HTML DOM into an infoset"
/// rules of the HTML Living Standard (13.2.9). A name that XML cannot hold is escaped with a <c>U</c> followed by six hexadecimal digits for
/// each character, a character that XML cannot hold becomes U+FFFD, and two hyphens in a comment are separated by a space. The walk is iterative.
/// </summary>
internal static class HtmlXmlWriter
{
    /// <summary>Writes the tree.</summary>
    /// <param name="document">The document node.</param>
    /// <param name="escapedNames">Whether a name had to be escaped, which no conforming document needs.</param>
    /// <returns>The XML text.</returns>
    internal static string Write(HtmlNode document, out bool escapedNames)
    {
        var xml = new StringBuilder();
        var escaped = false;
        var stack = new List<(HtmlNode Node, int Next)> { (document, 0) };
        while (stack.Count > 0)
        {
            var (node, next) = stack[stack.Count - 1];
            if (next >= node.Children.Count)
            {
                stack.RemoveAt(stack.Count - 1);
                if (node.Kind == HtmlNodeKind.Element)
                {
                    _ = xml.Append("</");
                    AppendName(xml, node.Name, ref escaped);
                    _ = xml.Append('>');
                }

                continue;
            }

            stack[stack.Count - 1] = (node, next + 1);
            var child = node.Children[next];
            switch (child.Kind)
            {
                case HtmlNodeKind.Text:
                    AppendText(xml, child.Text, attribute: false);
                    break;
                case HtmlNodeKind.Comment:
                    AppendComment(xml, child.Text);
                    break;
                case HtmlNodeKind.Element:
                    var parentNamespace = node.Kind == HtmlNodeKind.Element ? node.NamespaceUri : string.Empty;
                    AppendStartTag(xml, child, parentNamespace, ref escaped);
                    stack.Add((child, 0));
                    break;
                case HtmlNodeKind.Document:
                default:
                    break;
            }
        }

        escapedNames = escaped;
        return xml.ToString();
    }

    private static void AppendStartTag(StringBuilder xml, HtmlNode element, string parentNamespace, ref bool escaped)
    {
        _ = xml.Append('<');
        AppendName(xml, element.Name, ref escaped);
        if (element.NamespaceUri != parentNamespace)
        {
            _ = xml.Append(" xmlns=\"").Append(element.NamespaceUri).Append('"');
        }

        var written = new HashSet<string>(StringComparer.Ordinal);
        var declared = new HashSet<string>(StringComparer.Ordinal);
        foreach (var attribute in element.Attributes)
        {
            if (
                attribute.Prefix.Length == 0
                && (attribute.Name == "xmlns" || attribute.Name.StartsWith("xmlns:", StringComparison.Ordinal))
            )
            {
                continue;
            }

            var name = new StringBuilder();
            if (attribute.Prefix.Length > 0)
            {
                _ = name.Append(attribute.Prefix).Append(':');
            }

            AppendName(name, attribute.Name, ref escaped);
            if (!written.Add(name.ToString()))
            {
                continue;
            }

            if (attribute.Prefix.Length > 0 && attribute.Prefix != "xml" && declared.Add(attribute.Prefix))
            {
                _ = xml.Append(" xmlns:")
                    .Append(attribute.Prefix)
                    .Append("=\"")
                    .Append(attribute.NamespaceUri)
                    .Append('"');
            }

            _ = xml.Append(' ').Append(name).Append("=\"");
            AppendText(xml, attribute.Value, attribute: true);
            _ = xml.Append('"');
        }

        _ = xml.Append('>');
    }

    private static void AppendName(StringBuilder xml, string name, ref bool escaped)
    {
        var first = true;
        for (var i = 0; i < name.Length; i++)
        {
            var length =
                char.IsHighSurrogate(name[i]) && i + 1 < name.Length && char.IsLowSurrogate(name[i + 1]) ? 2 : 1;
            var value = length == 2 ? char.ConvertToUtf32(name[i], name[i + 1]) : name[i];
            var valid = value != ':' && (first ? XmlCharClass.IsNameStartChar(value) : XmlCharClass.IsNameChar(value));
            if (valid)
            {
                _ = xml.Append(name, i, length);
            }
            else
            {
                escaped = true;
                _ = xml.Append('U').Append(value.ToString("X6", CultureInfo.InvariantCulture));
            }

            first = false;
            i += length - 1;
        }
    }

    private static void AppendText(StringBuilder xml, string text, bool attribute)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                _ = xml.Append(c).Append(text[i + 1]);
                i++;
                continue;
            }

            switch (c)
            {
                case '&':
                    _ = xml.Append("&amp;");
                    break;
                case '<':
                    _ = xml.Append("&lt;");
                    break;
                case '>':
                    _ = xml.Append("&gt;");
                    break;
                case '"' when attribute:
                    _ = xml.Append("&quot;");
                    break;
                case '\t' when attribute:
                    _ = xml.Append("&#9;");
                    break;
                case '\n' when attribute:
                    _ = xml.Append("&#10;");
                    break;
                case '\r' when attribute:
                    _ = xml.Append("&#13;");
                    break;
                default:
                    _ = xml.Append(XmlCharClass.IsChar(c) ? c : '\uFFFD');
                    break;
            }
        }
    }

    private static void AppendComment(StringBuilder xml, string data)
    {
        _ = xml.Append("<!--");
        var previousHyphen = false;
        foreach (var c in data)
        {
            if (c == '-' && previousHyphen)
            {
                _ = xml.Append(' ');
            }

            _ = xml.Append(XmlCharClass.IsChar(c) || char.IsSurrogate(c) ? c : '\uFFFD');
            previousHyphen = c == '-';
        }

        if (previousHyphen)
        {
            _ = xml.Append(' ');
        }

        _ = xml.Append("-->");
    }
}
