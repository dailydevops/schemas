namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Strings;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// One function of the EXSLT Strings module (<c>http://exslt.org/strings</c>): <c>tokenize</c>, <c>split</c>, <c>padding</c>,
/// <c>align</c>, <c>concat</c>, <c>encode-uri</c>, <c>decode-uri</c>, and <c>replace</c>.
/// </summary>
/// <remarks>
/// Limitations: the module builds <c>token</c> elements for <c>tokenize</c> and <c>split</c> and a result tree fragment for
/// <c>replace</c>; the engine builds no nodes, so <c>tokenize</c> and <c>split</c> return a sequence of strings (the string value of
/// each token element) and <c>replace</c> returns a string. The replacement items of <c>replace</c> are taken as their string values.
/// <c>tokenize</c> skips empty tokens, <c>split</c> keeps them. The encodings of <c>encode-uri</c> and <c>decode-uri</c> are UTF-8,
/// ISO-8859-1, and US-ASCII (case-insensitive); an unsupported encoding gives the empty string. Reserved characters (<c>;/?:@&amp;=+$,[]</c>)
/// stay unescaped when <c>escape-reserved</c> is false; the characters that cannot be encoded in the encoding become <c>?</c>.
/// </remarks>
internal sealed class ExsltStringsFunction : XPathFunction
{
    private const string Whitespace = "\t\n\r ";
    private const string Unreserved = "-_.!~*'()";
    private const string Reserved = ";/?:@&=+$,[]";

    private static readonly XPathParameterType Any = new(XPathItemType.Item, Occurrence.ZeroOrMore);

    private readonly Func<XdmSequence[], XdmSequence> _body;

    private ExsltStringsFunction(string name, int min, int max, Func<XdmSequence[], XdmSequence> body)
        : base(ExsltStrings.Name(name), min, max, Parameters(max)) => _body = body;

    internal static ExsltStringsFunction[] Create() =>
        [
            new("tokenize", 1, 2, a => Strings(Tokenize(Text(a[0]), a.Length > 1 ? Text(a[1]) : Whitespace))),
            new("split", 1, 2, a => Strings(Split(Text(a[0]), a.Length > 1 ? Text(a[1]) : " "))),
            new("padding", 1, 2, a => Single(Padding(Number(a[0]), a.Length > 1 ? Text(a[1]) : " "))),
            new("align", 2, 3, a => Single(Align(Text(a[0]), Text(a[1]), a.Length > 2 ? Text(a[2]) : "left"))),
            new("concat", 1, 1, a => Single(Concat(a[0]))),
            new("encode-uri", 2, 3, a =>
                Single(Encode(Text(a[0]), Boolean(a[1]), a.Length > 2 ? Text(a[2]) : "UTF-8"))
            ),
            new("decode-uri", 1, 2, a => Single(Decode(Text(a[0]), a.Length > 1 ? Text(a[1]) : "UTF-8"))),
            new("replace", 3, 3, a => Single(Replace(Text(a[0]), Texts(a[1]), Texts(a[2])))),
        ];

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        invocation.Result = _body(invocation.Arguments.ToArray());
        return XPathEvaluationStatus.Ok;
    }

    private static XPathParameterType[] Parameters(int count)
    {
        var result = new XPathParameterType[count];
        for (var i = 0; i < count; i++)
        {
            result[i] = Any;
        }

        return result;
    }

    private static XdmSequence Single(string value) => XdmSequence.Create(XdmItem.FromString(value));

    private static XdmSequence Strings(List<string> values)
    {
        var items = new XdmItem[values.Count];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = XdmItem.FromString(values[i]);
        }

        return XdmSequence.Create(items);
    }

    private static string ItemText(XdmItem item)
    {
        if (item.TryGetNode(out var node))
        {
            return node.StringValue();
        }

        if (item.TryGetString(out var text) || item.TryGetUntypedAtomic(out text))
        {
            return text!;
        }

        if (item.TryGetBoolean(out var flag))
        {
            return flag ? "true" : "false";
        }

        if (item.TryGetInteger(out var integer))
        {
            return integer.ToString(CultureInfo.InvariantCulture);
        }

        if (item.TryGetDecimal(out var amount))
        {
            return amount.ToString();
        }

        return item.TryGetDouble(out var number) ? number.ToString("R", CultureInfo.InvariantCulture) : string.Empty;
    }

    private static string Text(XdmSequence sequence) => sequence.IsEmpty ? string.Empty : ItemText(sequence[0]);

    private static List<string> Texts(XdmSequence sequence)
    {
        var list = new List<string>(sequence.Count);
        for (var i = 0; i < sequence.Count; i++)
        {
            list.Add(ItemText(sequence[i]));
        }

        return list;
    }

    private static double Number(XdmSequence sequence)
    {
        if (sequence.IsEmpty)
        {
            return double.NaN;
        }

        var item = sequence[0];
        if (item.TryGetDouble(out var value))
        {
            return value;
        }

        if (item.TryGetInteger(out var integer))
        {
            return integer;
        }

        return double.TryParse(ItemText(item), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            ? value
            : double.NaN;
    }

    private static bool Boolean(XdmSequence sequence)
    {
        if (sequence.IsEmpty)
        {
            return false;
        }

        var item = sequence[0];
        if (item.TryGetBoolean(out var flag))
        {
            return flag;
        }

        if (item.IsNode)
        {
            return true;
        }

        if (item.TryGetDouble(out var number))
        {
            return number != 0 && !double.IsNaN(number);
        }

        return item.TryGetInteger(out var integer) ? integer != 0 : ItemText(item).Length > 0;
    }

    private static List<string> Tokenize(string value, string delimiters)
    {
        var result = new List<string>();
        if (delimiters.Length == 0)
        {
            foreach (var character in value)
            {
                result.Add(character.ToString());
            }

            return result;
        }

        var start = 0;
        for (var i = 0; i <= value.Length; i++)
        {
            if (i < value.Length && !In(delimiters, value[i]))
            {
                continue;
            }

            if (i > start)
            {
                result.Add(value.Substring(start, i - start));
            }

            start = i + 1;
        }

        return result;
    }

    private static List<string> Split(string value, string pattern)
    {
        var result = new List<string>();
        if (value.Length == 0)
        {
            return result;
        }

        if (pattern.Length == 0)
        {
            foreach (var character in value)
            {
                result.Add(character.ToString());
            }

            return result;
        }

        var start = 0;
        int index;
        while ((index = value.IndexOf(pattern, start, StringComparison.Ordinal)) >= 0)
        {
            result.Add(value.Substring(start, index - start));
            start = index + pattern.Length;
        }

        result.Add(value.Substring(start));
        return result;
    }

    private static bool In(string set, char c)
    {
        foreach (var candidate in set)
        {
            if (candidate == c)
            {
                return true;
            }
        }

        return false;
    }

    private static string Padding(double length, string characters)
    {
        if (double.IsNaN(length) || length < 1 || characters.Length == 0 || length > int.MaxValue / 2)
        {
            return string.Empty;
        }

        var count = (int)System.Math.Round(length, MidpointRounding.AwayFromZero);
        var builder = new StringBuilder(count);
        for (var i = 0; i < count; i++)
        {
            _ = builder.Append(characters[i % characters.Length]);
        }

        return builder.ToString();
    }

    private static string Align(string value, string padding, string alignment)
    {
        var width = padding.Length;
        var builder = new StringBuilder(width);
        if (value.Length >= width)
        {
            var excess = value.Length - width;
            var from = alignment switch
            {
                "right" => excess,
                "center" => excess / 2,
                _ => 0,
            };
            return builder.Append(value, from, width).ToString();
        }

        var free = width - value.Length;
        var head = alignment switch
        {
            "right" => free,
            "center" => free / 2,
            _ => 0,
        };
        _ = builder.Append(padding, 0, head).Append(value);
        return builder.Append(padding, head + value.Length, width - head - value.Length).ToString();
    }

    private static string Concat(XdmSequence nodes)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < nodes.Count; i++)
        {
            _ = builder.Append(ItemText(nodes[i]));
        }

        return builder.ToString();
    }

    private static Encoding? Resolve(string name) =>
        name.ToUpperInvariant() switch
        {
            "UTF-8" or "UTF8" => new UTF8Encoding(false),
            "ISO-8859-1" or "LATIN1" => Encoding.GetEncoding("ISO-8859-1"),
            "US-ASCII" or "ASCII" => Encoding.ASCII,
            _ => null,
        };

    private static string Encode(string value, bool escapeReserved, string encodingName)
    {
        var encoding = Resolve(encodingName);
        if (encoding is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (
                (c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9')
                || In(Unreserved, c)
                || (!escapeReserved && In(Reserved, c))
            )
            {
                _ = builder.Append(c);
                continue;
            }

            var length = char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]) ? 2 : 1;
            foreach (var b in encoding.GetBytes(value.Substring(i, length)))
            {
                _ = builder.Append('%').Append(b.ToString("X2", CultureInfo.InvariantCulture));
            }

            i += length - 1;
        }

        return builder.ToString();
    }

    private static int Hex(char c) =>
        c is >= '0' and <= '9' ? c - '0'
        : c is >= 'a' and <= 'f' ? c - 'a' + 10
        : c is >= 'A' and <= 'F' ? c - 'A' + 10
        : -1;

    private static string Decode(string value, string encodingName)
    {
        var encoding = Resolve(encodingName);
        if (encoding is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        var bytes = new List<byte>();
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '%' && i + 2 < value.Length && Hex(value[i + 1]) >= 0 && Hex(value[i + 2]) >= 0)
            {
                bytes.Add((byte)((Hex(value[i + 1]) << 4) | Hex(value[i + 2])));
                i += 2;
                continue;
            }

            Flush(builder, bytes, encoding);
            _ = builder.Append(value[i]);
        }

        Flush(builder, bytes, encoding);
        return builder.ToString();
    }

    private static void Flush(StringBuilder builder, List<byte> bytes, Encoding encoding)
    {
        if (bytes.Count == 0)
        {
            return;
        }

        _ = builder.Append(encoding.GetString(bytes.ToArray()));
        bytes.Clear();
    }

    private static string Replace(string value, List<string> search, List<string> replacement)
    {
        var builder = new StringBuilder(value.Length);
        var position = 0;
        while (position < value.Length)
        {
            var matched = -1;
            for (var i = 0; i < search.Count; i++)
            {
                if (search[i].Length > 0 && string.CompareOrdinal(value, position, search[i], 0, search[i].Length) == 0)
                {
                    matched = i;
                    break;
                }
            }

            if (matched < 0)
            {
                _ = builder.Append(value[position++]);
                continue;
            }

            if (matched < replacement.Count)
            {
                _ = builder.Append(replacement[matched]);
            }

            position += search[matched].Length;
        }

        return builder.ToString();
    }
}
