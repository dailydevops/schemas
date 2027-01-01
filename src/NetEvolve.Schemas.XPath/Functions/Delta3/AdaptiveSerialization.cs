namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The adaptive output method (XSLT and XQuery Serialization 3.1, 9): every item in a readable form that mirrors the syntax of XPath
/// constructors, so that any instance of the data model can be written without an error.
/// </summary>
internal static class AdaptiveSerialization
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";
    private const string MathNamespace = "http://www.w3.org/2005/xpath-functions/math";
    private const string MapNamespace = "http://www.w3.org/2005/xpath-functions/map";
    private const string ArrayNamespace = "http://www.w3.org/2005/xpath-functions/array";
    private const string SchemaNamespace = "http://www.w3.org/2001/XMLSchema";

    private static readonly SourceSpan NoLocation = new(-1, 0);

    /// <summary>Serializes the items, each followed by the item separator but the last.</summary>
    /// <param name="items">The sequence.</param>
    /// <param name="parameters">The serialization parameters.</param>
    /// <param name="limits">The evaluation limits.</param>
    /// <returns>The text.</returns>
    public static string Serialize(in XdmSequence items, SerializationParameters parameters, XPathLimits limits)
    {
        var output = new StringBuilder();
        var separator = parameters.ItemSeparator ?? "\n";
        for (var i = 0; i < items.Count; i++)
        {
            if (i > 0)
            {
                _ = output.Append(separator);
            }

            WriteItem(items[i], output, parameters, limits, 1);
        }

        return output.ToString();
    }

    private static void WriteItem(
        in XdmItem item,
        StringBuilder output,
        SerializationParameters parameters,
        XPathLimits limits,
        int depth
    )
    {
        limits.ThrowIfTooDeep(depth, NoLocation);
        if (item.TryGetJNode(out var jnode))
        {
            // The value is written like an array member: one item stands for itself, any other length is parenthesized.
            WriteMember(jnode.Value, output, parameters, limits, depth);
        }
        else if (item.TryGetFunction(out var function))
        {
            WriteFunction(function!, output, parameters, limits, depth);
        }
        else if (item.TryGetNode(out var node))
        {
            WriteNode(in item, in node, output, limits);
        }
        else
        {
            WriteAtomic(in item, output, parameters);
        }
    }

    private static void WriteNode(in XdmItem item, in XPathNode node, StringBuilder output, XPathLimits limits)
    {
        switch (node.Kind)
        {
            case XdmNodeKind.Attribute:
                _ = output.Append(QualifiedName(in node)).Append("=\"");
                AppendAttributeValue(node.StringValue(), output);
                _ = output.Append('"');
                break;
            case XdmNodeKind.Namespace:
                var prefix = node.NamespacePrefix();
                _ = output.Append(prefix.Length == 0 ? "xmlns" : "xmlns:" + prefix).Append("=\"");
                AppendAttributeValue(node.StringValue(), output);
                _ = output.Append('"');
                break;
            default:
                _ = output.Append(
                    SerializeFunction.SerializeItems(
                        XdmSequence.Create(item),
                        SerializationParameters.ForNode(SerializationMethod.Xml),
                        limits
                    )
                );
                break;
        }
    }

    private static string QualifiedName(in XPathNode node)
    {
        var names = node.Tree!.Names;
        var name = node.Name();
        var prefix = names.GetString(name.Prefix);
        var local = names.GetString(name.Local);
        return prefix.Length == 0 ? local : prefix + ":" + local;
    }

    private static void AppendAttributeValue(string value, StringBuilder output)
    {
        foreach (var c in value)
        {
            _ = c switch
            {
                '&' => output.Append("&amp;"),
                '<' => output.Append("&lt;"),
                '"' => output.Append("&quot;"),
                '\t' => output.Append("&#9;"),
                '\n' => output.Append("&#10;"),
                '\r' => output.Append("&#13;"),
                _ => output.Append(c),
            };
        }
    }

    private static void WriteAtomic(in XdmItem item, StringBuilder output, SerializationParameters parameters)
    {
        switch (item.Kind)
        {
            case XdmItemKind.Boolean:
                _ = item.TryGetBoolean(out var flag);
                _ = output.Append(flag ? "true()" : "false()");
                break;
            case XdmItemKind.XsString:
            case XdmItemKind.UntypedAtomic:
            case XdmItemKind.AnyUri:
                _ = output.Append(QuotedString(StringFunction.OfAtomic(in item), parameters.CharacterMap));
                break;
            case XdmItemKind.XsInteger:
            case XdmItemKind.XsDecimal:
                _ = output.Append(StringFunction.OfAtomic(in item));
                break;
            case XdmItemKind.XsDouble:
                _ = item.TryGetDouble(out var number);
                _ = output.Append(FormatDouble(number));
                break;
            case XdmItemKind.QName:
            case XdmItemKind.Notation:
                _ = output.Append(UriQualifiedName(in item));
                break;
            default:
                _ = output
                    .Append("xs:")
                    .Append(TypeName(item.Kind))
                    .Append("(\"")
                    .Append(DoubleQuotes(StringFunction.OfAtomic(in item)))
                    .Append("\")");
                break;
        }
    }

    private static string QuotedString(string value, CharacterMap? map) =>
        "\"" + (map is null ? DoubleQuotes(value) : map.Apply(value, DoubleQuotes)) + "\"";

    internal static string DoubleQuotes(string text)
    {
        var output = new StringBuilder(text.Length + 2);
        foreach (var c in text)
        {
            _ = c == '"' ? output.Append("\"\"") : output.Append(c);
        }

        return output.ToString();
    }

    private static string UriQualifiedName(in XdmItem item)
    {
        _ = item.TryGetQName(out var name);
        return "Q{" + name!.Name.NamespaceName + "}" + name.Name.LocalName;
    }

    // format-number(?, '0.0##########################e0'): one digit before the point, at least one after, and the exponent.
    internal static string FormatDouble(double value)
    {
        if (double.IsNaN(value))
        {
            return "NaN";
        }

        if (double.IsInfinity(value))
        {
            return value > 0 ? "INF" : "-INF";
        }

        var shortest = Math.Abs(value).ToString("R", CultureInfo.InvariantCulture);
        var sign = BitConverter.DoubleToInt64Bits(value) < 0 ? "-" : string.Empty;
        var exponent = 0;
        var marker = shortest.AsSpan().IndexOf('E');
        if (marker >= 0)
        {
            exponent = ExponentOf(shortest, marker + 1);
            shortest = shortest.AsSpan(0, marker).ToString();
        }

        var point = shortest.AsSpan().IndexOf('.');
        var integerWidth = point < 0 ? shortest.Length : point;
        var digits = point < 0 ? shortest : shortest.Remove(point, 1);
        var position = integerWidth + exponent;
        var lead = 0;
        while (lead < digits.Length && digits[lead] == '0')
        {
            lead++;
        }

        digits = digits.Substring(lead).TrimEnd('0');
        position -= lead;
        if (digits.Length == 0)
        {
            return sign + "0.0e0";
        }

        var fraction = digits.Length > 1 ? digits.Substring(1) : "0";
        return sign + digits[0] + "." + fraction + "e" + (position - 1).ToString(CultureInfo.InvariantCulture);
    }

    // The signed exponent of "E-05" or "E+20" from the digits after the E.
    private static int ExponentOf(string text, int start)
    {
        var negative = text[start] == '-';
        var result = 0;
        for (var i = start; i < text.Length; i++)
        {
            if (text[i] is >= '0' and <= '9')
            {
                result = (result * 10) + (text[i] - '0');
            }
        }

        return negative ? -result : result;
    }

    private static string TypeName(XdmItemKind kind) =>
        kind switch
        {
            XdmItemKind.XsFloat => "float",
            XdmItemKind.Duration => "duration",
            XdmItemKind.YearMonthDuration => "yearMonthDuration",
            XdmItemKind.DayTimeDuration => "dayTimeDuration",
            XdmItemKind.DateTime => "dateTime",
            XdmItemKind.Date => "date",
            XdmItemKind.Time => "time",
            XdmItemKind.GYearMonth => "gYearMonth",
            XdmItemKind.GYear => "gYear",
            XdmItemKind.GMonthDay => "gMonthDay",
            XdmItemKind.GDay => "gDay",
            XdmItemKind.GMonth => "gMonth",
            XdmItemKind.HexBinary => "hexBinary",
            XdmItemKind.Base64Binary => "base64Binary",
            _ => "anyAtomicType",
        };

    private static void WriteFunction(
        XdmFunction function,
        StringBuilder output,
        SerializationParameters parameters,
        XPathLimits limits,
        int depth
    )
    {
        switch (function)
        {
            case XdmArray array:
                _ = output.Append('[');
                for (var i = 0; i < array.Size; i++)
                {
                    if (i > 0)
                    {
                        _ = output.Append(',');
                    }

                    WriteMember(array[i], output, parameters, limits, depth);
                }

                _ = output.Append(']');
                break;
            case XdmMap map:
                _ = output.Append(parameters.IsVersion40 ? "{" : "map{");
                var first = true;
                foreach (var entry in map.Entries())
                {
                    if (!first)
                    {
                        _ = output.Append(',');
                    }

                    first = false;
                    WriteItem(entry.Key, output, parameters, limits, depth + 1);
                    _ = output.Append(':');
                    WriteMember(entry.Value, output, parameters, limits, depth);
                }

                _ = output.Append('}');
                break;
            default:
                _ = output
                    .Append(FunctionName(function))
                    .Append('#')
                    .Append(function.Arity.ToString(CultureInfo.InvariantCulture));
                break;
        }
    }

    // A member or a map value is a sequence: one item stands for itself, any other length is parenthesized.
    private static void WriteMember(
        in XdmSequence sequence,
        StringBuilder output,
        SerializationParameters parameters,
        XPathLimits limits,
        int depth
    )
    {
        if (sequence.Count == 1)
        {
            WriteItem(sequence[0], output, parameters, limits, depth + 1);
            return;
        }

        _ = output.Append('(');
        for (var i = 0; i < sequence.Count; i++)
        {
            if (i > 0)
            {
                _ = output.Append(',');
            }

            WriteItem(sequence[i], output, parameters, limits, depth + 1);
        }

        _ = output.Append(')');
    }

    private static string FunctionName(XdmFunction function)
    {
        var name = function.Name;
        if (name is null)
        {
            return "(anonymous-function)";
        }

        var prefix = name.Value.NamespaceName switch
        {
            FunctionNamespace => "fn",
            MathNamespace => "math",
            MapNamespace => "map",
            ArrayNamespace => "array",
            SchemaNamespace => "xs",
            _ => null,
        };
        return prefix is null
            ? "Q{" + name.Value.NamespaceName + "}" + name.Value.LocalName
            : prefix + ":" + name.Value.LocalName;
    }
}
