namespace NetEvolve.Schemas.XPath.Functions.ElementMaps;

using System;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>The names of element and attribute nodes as the two functions read and write them.</summary>
internal static class ElementNames
{
    internal const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";
    internal const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    private static readonly char[] Whitespace = [' ', '\t', '\r', '\n'];

    internal static string Namespace(in XPathNode node) => node.Tree!.Names.GetString(node.Name().NamespaceUri);

    internal static string Local(in XPathNode node) => node.Tree!.Names.GetString(node.Name().Local);

    /// <summary>The key of a conversion plan: <c>Q{uri}local</c>, or the local name alone in no namespace.</summary>
    internal static string PlanName(in XPathNode node) => Expanded(Namespace(in node), Local(in node));

    internal static string Expanded(string uri, string local) => uri.Length == 0 ? local : $"Q{{{uri}}}{local}";

    internal static string Trim(string value) => value.Trim(Whitespace);

    internal static bool IsWhitespace(string value) => Trim(value).Length == 0;

    /// <summary>Determines whether an element has the attribute <c>xsi:nil="true"</c>.</summary>
    internal static bool HasNilAttribute(in XPathNode element)
    {
        for (var a = element.FirstAttribute(); !a.IsEmpty(); a = a.NextAttribute())
        {
            if (Namespace(in a) == XsiNamespace && Local(in a) == "nil")
            {
                return Trim(a.StringValue()) is "true" or "1";
            }
        }

        return false;
    }

    /// <summary>The key of an element or attribute in the output, without the attribute marker.</summary>
    /// <param name="node">The element or attribute.</param>
    /// <param name="parentUri">The namespace of the parent element; <see langword="null"/> for the element passed to the function.</param>
    /// <param name="options">The options of the call.</param>
    internal static string Key(in XPathNode node, string? parentUri, ElementMapOptions options)
    {
        var uri = Namespace(in node);
        var local = Local(in node);
        var attribute = node.Kind == XdmNodeKind.Attribute;
        if (options.EscapeNames)
        {
            local = Decode(local);
        }

        if (attribute && uri == XmlNamespace)
        {
            return "xml:" + local;
        }

        return options.NameFormat switch
        {
            NameFormat.Local => local,
            NameFormat.Lexical => Lexical(in node, local),
            NameFormat.EQName => Expanded(uri, local),
            _ when attribute => Expanded(uri, local),
            _ when parentUri is null => Expanded(uri, local),
            _ => uri == parentUri ? local : $"Q{{{uri}}}{local}",
        };
    }

    private static string Lexical(in XPathNode node, string local)
    {
        var name = LexicalNames.Get(node.Tree!.Names, node.Name());
        var colon = name.AsSpan().IndexOf(':');
        return colon < 0 ? local : $"{name.Remove(colon)}:{local}";
    }

    /// <summary>
    /// Replaces the escape sequences <c>_xHHHH_</c> of a local name (the SQL/XML mapping of names). A name is decoded only when
    /// encoding the result gives the name again.
    /// </summary>
    internal static string Decode(string name)
    {
        if (name == "_x_")
        {
            return string.Empty;
        }

        var decoded = new System.Text.StringBuilder(name.Length);
        for (var i = 0; i < name.Length; i++)
        {
            if (TryReadEscape(name, i, out var codePoint, out var length))
            {
                _ = decoded.Append(char.ConvertFromUtf32(codePoint));
                i += length - 1;
            }
            else
            {
                _ = decoded.Append(name[i]);
            }
        }

        var result = decoded.ToString();
        return Encode(result) == name ? result : name;
    }

    private static bool TryReadEscape(string name, int start, out int codePoint, out int length)
    {
        codePoint = 0;
        length = 0;
        if (name[start] != '_' || start + 1 >= name.Length || name[start + 1] != 'x')
        {
            return false;
        }

        var end = start + 2;
        while (end < name.Length && end - start - 2 < 6 && Uri.IsHexDigit(name[end]))
        {
            codePoint = (codePoint * 16) + Uri.FromHex(name[end]);
            end++;
        }

        length = end - start + 1;
        return (end - start - 2) is 4 or 6
            && end < name.Length
            && name[end] == '_'
            && codePoint is (>= 0x20 and < 0xD800) or (>= 0xE000 and <= 0xFFFD) or (>= 0x10000 and <= 0x10FFFF);
    }

    /// <summary>Escapes a key as the SQL/XML mapping of names does: the inverse of <see cref="Decode"/>.</summary>
    internal static string Encode(string key)
    {
        if (key.Length == 0)
        {
            return "_x_";
        }

        var encoded = new System.Text.StringBuilder(key.Length);
        for (var i = 0; i < key.Length; i++)
        {
            var pair = char.IsSurrogatePair(key, i);
            var codePoint = pair ? char.ConvertToUtf32(key, i) : key[i];
            var allowed =
                pair ? codePoint <= 0xEFFFF
                : i == 0 ? XmlNames.IsNCNameStart(key[i])
                : XmlNames.IsNCNameChar(key[i]);
            if (!allowed || (key[i] == '_' && i + 1 < key.Length && key[i + 1] == 'x'))
            {
                _ = encoded
                    .Append("_x")
                    .Append(
                        codePoint.ToString(
                            codePoint > 0xFFFF ? "X6" : "X4",
                            System.Globalization.CultureInfo.InvariantCulture
                        )
                    )
                    .Append('_');
            }
            else
            {
                _ = encoded.Append(key, i, pair ? 2 : 1);
            }

            i += pair ? 1 : 0;
        }

        return encoded.ToString();
    }
}
