namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The json output method (XSLT and XQuery Serialization 3.1, 10): arrays, maps, numbers, booleans, strings, and the empty sequence as null.</summary>
internal static class JsonSerialization
{
    private static readonly SourceSpan NoLocation = new(-1, 0);
    private static readonly Func<string, string> Escape = static value => EscapeString(value, true);
    private static readonly Func<string, string> EscapeKeepingSolidus = static value => EscapeString(value, false);

    /// <summary>Serializes a sequence of at most one item.</summary>
    /// <param name="items">The sequence.</param>
    /// <param name="parameters">The serialization parameters.</param>
    /// <param name="limits">The evaluation limits.</param>
    /// <returns>The JSON text.</returns>
    /// <exception cref="Errors.XPathException">The sequence has several items (SERE0023), a number is not finite (SERE0020), two keys are equal (SERE0022), or an item cannot be written (SENR0001).</exception>
    public static string Serialize(in XdmSequence items, SerializationParameters parameters, XPathLimits limits)
    {
        var output = new StringBuilder();
        var writer = new Writer(output, parameters, limits);
        if (!parameters.JsonLines)
        {
            writer.WriteSequence(in items, 0);
            return output.ToString();
        }

        // json-lines: every item is its own JSON text, the texts are joined by one U+000A and the empty input is empty.
        for (var i = 0; i < items.Count; i++)
        {
            if (i > 0)
            {
                _ = output.Append('\n');
            }

            writer.WriteItem(items[i], 1);
        }

        return output.ToString();
    }

    /// <summary>Quotes a string and escapes it as JSON text, the character map applied first.</summary>
    /// <param name="value">The value.</param>
    /// <param name="map">The character map, or <see langword="null"/>.</param>
    /// <param name="escapeSolidus">Whether <c>/</c> is written as <c>\/</c>.</param>
    /// <returns>The quoted string.</returns>
    internal static string Quote(string value, CharacterMap? map, bool escapeSolidus = true)
    {
        var escape = escapeSolidus ? Escape : EscapeKeepingSolidus;
        return "\"" + (map is null ? escape(value) : map.Apply(value, escape)) + "\"";
    }

    private static string EscapeString(string value, bool escapeSolidus)
    {
        var output = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            switch (c)
            {
                case '"':
                    _ = output.Append("\\\"");
                    break;
                case '\\':
                    _ = output.Append("\\\\");
                    break;
                case '/' when escapeSolidus:
                    _ = output.Append("\\/");
                    break;
                case '\b':
                    _ = output.Append("\\b");
                    break;
                case '\f':
                    _ = output.Append("\\f");
                    break;
                case '\n':
                    _ = output.Append("\\n");
                    break;
                case '\r':
                    _ = output.Append("\\r");
                    break;
                case '\t':
                    _ = output.Append("\\t");
                    break;
                default:
                    if (c < ' ' || (c >= '\u007f' && c <= '\u009f'))
                    {
                        _ = output.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        _ = output.Append(c);
                    }

                    break;
            }
        }

        return output.ToString();
    }

    private sealed class Writer
    {
        private readonly StringBuilder _output;
        private readonly SerializationParameters _parameters;
        private readonly XPathLimits _limits;

        public Writer(StringBuilder output, SerializationParameters parameters, XPathLimits limits)
        {
            _output = output;
            _parameters = parameters;
            _limits = limits;
        }

        // A sequence is one JSON value: the empty sequence is null, one item is its value, several items are an error.
        public void WriteSequence(in XdmSequence sequence, int depth)
        {
            switch (sequence.Count)
            {
                case 0:
                    _ = _output.Append("null");
                    return;
                case 1:
                    WriteItem(sequence[0], depth + 1);
                    return;
                default:
                    throw SerializeErrors.SequenceTooLong();
            }
        }

        public void WriteItem(in XdmItem item, int depth)
        {
            _limits.ThrowIfTooDeep(depth, NoLocation);
            // A JNode is written as its value. A loop, so that a JNode that wraps a JNode adds no level of indentation or recursion.
            var current = item;
            while (current.TryGetJNode(out var jnode))
            {
                var value = jnode.Value;
                if (value.Count != 1)
                {
                    WriteSequence(in value, depth);
                    return;
                }

                current = value[0];
            }

            if (current.TryGetFunction(out var function))
            {
                switch (function)
                {
                    case XdmArray array:
                        WriteArray(array, depth);
                        return;
                    case XdmMap map:
                        WriteMap(map, depth);
                        return;
                    default:
                        throw SerializeErrors.NotSerializable();
                }
            }

            if (current.TryGetNode(out _))
            {
                var text = SerializeFunction.SerializeItems(
                    XdmSequence.Create(current),
                    SerializationParameters.ForNode(_parameters.JsonNodeOutputMethod),
                    _limits
                );
                _ = _output.Append(Quote(text, _parameters.CharacterMap, _parameters.EscapeSolidus));
                return;
            }

            WriteAtomic(in current);
        }

        private void WriteAtomic(in XdmItem item)
        {
            if (item.TryGetBoolean(out var flag))
            {
                _ = _output.Append(flag ? "true" : "false");
                return;
            }

            // The QName fn:null stands for JSON null: it is the value that the null option of fn:parse-json suggests (XPath 4.0).
            if (
                item.TryGetQName(out var qName)
                && qName is { Name: { LocalName: "null" } name }
                && string.Equals(name.NamespaceName, "http://www.w3.org/2005/xpath-functions", StringComparison.Ordinal)
            )
            {
                _ = _output.Append("null");
                return;
            }

            if (item.Kind is XdmItemKind.XsDouble or XdmItemKind.XsFloat)
            {
                _ = item.TryGetDouble(out var value);
                if (double.IsNaN(value) || double.IsInfinity(value))
                {
                    throw SerializeErrors.NotAJsonNumber();
                }
            }

            var text = StringFunction.OfAtomic(in item);
            _ = item.Kind
                is XdmItemKind.XsInteger
                    or XdmItemKind.XsDecimal
                    or XdmItemKind.XsDouble
                    or XdmItemKind.XsFloat
                ? _output.Append(text)
                : _output.Append(Quote(text, _parameters.CharacterMap, _parameters.EscapeSolidus));
        }

        private void WriteArray(XdmArray array, int depth)
        {
            if (array.Size == 0)
            {
                _ = _output.Append("[]");
                return;
            }

            _ = _output.Append('[');
            for (var i = 0; i < array.Size; i++)
            {
                if (i > 0)
                {
                    _ = _output.Append(',');
                }

                NewLine(depth);
                WriteSequence(array[i], depth);
            }

            NewLine(depth - 1);
            _ = _output.Append(']');
        }

        private void WriteMap(XdmMap map, int depth)
        {
            if (map.Count == 0)
            {
                _ = _output.Append("{}");
                return;
            }

            _ = _output.Append('{');
            var seen = _parameters.AllowDuplicateNames ? null : new HashSet<string>(StringComparer.Ordinal);
            var first = true;
            foreach (var entry in map.Entries())
            {
                var key = StringFunction.OfAtomic(entry.Key);
                if (seen is not null && !seen.Add(key))
                {
                    throw SerializeErrors.DuplicateName();
                }

                if (!first)
                {
                    _ = _output.Append(',');
                }

                first = false;
                NewLine(depth);
                _ = _output
                    .Append(Quote(key, _parameters.CharacterMap, _parameters.EscapeSolidus))
                    .Append(_parameters.Indent ? ": " : ":");
                WriteSequence(entry.Value, depth);
            }

            NewLine(depth - 1);
            _ = _output.Append('}');
        }

        private void NewLine(int depth)
        {
            // json-lines keeps every item on one line, so the line breaks of indent are dropped.
            if (!_parameters.Indent || _parameters.JsonLines)
            {
                return;
            }

            _ = _output.Append(IndentationText.Create(_parameters.IndentUnit, depth));
        }
    }
}
