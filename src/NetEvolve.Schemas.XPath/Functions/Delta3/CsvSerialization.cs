namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Text;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The csv output method (XSLT and XQuery Serialization 4.0, draft): the record of <c>fn:parse-csv</c>, a sequence of arrays, or a
/// JNode that holds one of them. Every row, a header row included, ends with a line feed; the <c>line-ending</c> parameter replaces it
/// afterwards in <see cref="SerializeFunction.SerializeItems"/>, like every other line feed.
/// </summary>
internal static class CsvSerialization
{
    private const string RowsKey = "rows";
    private const string ColumnsKey = "columns";

    /// <summary>Serializes the CSV structure.</summary>
    /// <param name="items">The input.</param>
    /// <param name="parameters">The serialization parameters.</param>
    /// <param name="limits">The evaluation limits.</param>
    /// <returns>The CSV text, with line feeds as row ends.</returns>
    /// <exception cref="Errors.XPathException">The input is not a CSV structure or a field cannot be cast to a string (SERE0025), or a character cannot be represented in the encoding (SERE0008).</exception>
    public static string Serialize(in XdmSequence items, SerializationParameters parameters, XPathLimits limits)
    {
        var input = items;
        if (input.Count == 1 && input[0].TryGetJNode(out var jnode))
        {
            input = jnode.Value;
        }

        var output = new StringBuilder();
        if (input.Count == 1 && input[0].TryGetFunction(out var function) && function is XdmMap map)
        {
            // Both entries of the record allow the empty sequence, so one of them may be absent; a map with neither is no CSV record.
            var hasRows = map.TryGet(XdmItem.FromString(RowsKey), out var rows);
            if (!map.TryGet(XdmItem.FromString(ColumnsKey), out var columns) && !hasRows)
            {
                throw SerializeErrors.NotCsvInput();
            }

            // The header is a row of the strings of the columns entry; an empty entry writes none.
            if (parameters.CsvHeader && columns.Count > 0)
            {
                WriteHeader(in columns, parameters, output);
            }

            WriteRows(in rows, parameters, limits, output);
        }
        else
        {
            WriteRows(in input, parameters, limits, output);
        }

        return output.ToString();
    }

    private static void WriteHeader(in XdmSequence columns, SerializationParameters parameters, StringBuilder output)
    {
        for (var i = 0; i < columns.Count; i++)
        {
            WriteField(i, FieldText(columns[i]), parameters, output);
        }

        _ = output.Append('\n');
    }

    private static void WriteRows(
        in XdmSequence rows,
        SerializationParameters parameters,
        XPathLimits limits,
        StringBuilder output
    )
    {
        for (var i = 0; i < rows.Count; i++)
        {
            limits.ThrowIfTooDeep(1, new(-1, 0));
            if (!rows[i].TryGetFunction(out var function) || function is not XdmArray array)
            {
                throw SerializeErrors.NotCsvInput();
            }

            var index = 0;
            WriteMembers(array, 1, ref index, parameters, limits, output);

            _ = output.Append('\n');
        }
    }

    // A row is cast to array(xs:anyAtomicType)*: every item of every member is a field, and a nested array is atomized.
    private static void WriteMembers(
        XdmArray array,
        int depth,
        ref int index,
        SerializationParameters parameters,
        XPathLimits limits,
        StringBuilder output
    )
    {
        limits.ThrowIfTooDeep(depth, new(-1, 0));
        for (var member = 0; member < array.Size; member++)
        {
            var value = array[member];
            for (var i = 0; i < value.Count; i++)
            {
                if (value[i].TryGetFunction(out var function) && function is XdmArray nested)
                {
                    WriteMembers(nested, depth + 1, ref index, parameters, limits, output);
                }
                else
                {
                    WriteField(index++, FieldText(value[i]), parameters, output);
                }
            }
        }
    }

    // The string of an atomic value or a node; anything else cannot be cast to xs:string.
    private static string FieldText(in XdmItem item)
    {
        if (item.IsJNode || item.TryGetFunction(out _))
        {
            throw SerializeErrors.NotCsvInput();
        }

        return item.TryGetNode(out var node) ? node.Node.StringValue : StringFunction.OfAtomic(in item);
    }

    private static void WriteField(int index, string value, SerializationParameters parameters, StringBuilder output)
    {
        if (index > 0)
        {
            _ = output.Append(parameters.CsvSeparator);
        }

        // Steps in order: character map, normalization (and the check of the encoding), quoting, line endings.
        var text = parameters.CharacterMap is { } map
            ? map.Apply(value, part => SerializationEncoding.ApplyToText(part, parameters))
            : SerializationEncoding.ApplyToText(value, parameters);
        var quote = parameters.CsvQuoteCharacter;
        var quoted =
            text.AsSpan().IndexOfAny(parameters.CsvSeparator, quote) >= 0 || text.AsSpan().IndexOfAny('\n', '\r') >= 0;
        if (quoted)
        {
            _ = output.Append(quote);
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                _ = output.Append('\n');
            }
            else
            {
                if (c == quote)
                {
                    _ = output.Append(quote);
                }

                _ = output.Append(c);
            }
        }

        if (quoted)
        {
            _ = output.Append(quote);
        }
    }
}
