namespace NetEvolve.Schemas.XPath.Functions.Csv;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.XPath.Context;

/// <summary>The parsed CSV data: the column names and the data rows, with the options already applied (Functions and Operators 4.0, CSV).</summary>
internal sealed class CsvTable
{
    private static readonly char[] Whitespace = [' ', '\t', '\n', '\r'];

    private CsvTable(string[] columns, List<string[]> rows)
    {
        Columns = columns;
        Rows = rows;
    }

    /// <summary>Gets the column names, empty when there are none.</summary>
    internal string[] Columns { get; }

    /// <summary>Gets the data rows; a blank row has no field.</summary>
    internal List<string[]> Rows { get; }

    /// <summary>Parses CSV text.</summary>
    /// <param name="text">The input.</param>
    /// <param name="options">The options.</param>
    /// <param name="context">The evaluation context, which is charged for the work.</param>
    /// <returns>The table.</returns>
    /// <exception cref="Errors.XPathException">A quoted field is not closed correctly (FOCV0001), or a limit is exceeded.</exception>
    internal static CsvTable Parse(string text, CsvOptions options, XPathEvaluationContext context)
    {
        context.Charge(text.Length);
        var rows = ReadRows(new StringBuilder(text).Replace("\r\n", "\n").Replace('\r', '\n').ToString(), options);

        var columns = options.ColumnNames;
        var width = rows.Count > 0 ? rows[0].Length : 0;
        if (options.HeaderRow && rows.Count > 0)
        {
            var header = Select(rows[0], options.SelectColumns);
            rows.RemoveAt(0);
            columns = new string[header.Length];
            for (var i = 0; i < header.Length; i++)
            {
                columns[i] = header[i].Trim(Whitespace);
            }
        }

        var select = options.SelectColumns;
        if (select.Length > 0 || options.TrimRows)
        {
            for (var i = 0; i < rows.Count; i++)
            {
                context.Charge(select.Length > 0 ? select.Length : width);
                rows[i] = select.Length > 0 ? Select(rows[i], select) : Resize(rows[i], width);
            }
        }

        return new CsvTable(columns, rows);
    }

    private static string[] Select(string[] row, long[] columns)
    {
        if (columns.Length == 0)
        {
            return row;
        }

        var result = new string[columns.Length];
        for (var i = 0; i < columns.Length; i++)
        {
            result[i] = columns[i] >= 1 && columns[i] <= row.Length ? row[columns[i] - 1] : string.Empty;
        }

        return result;
    }

    private static string[] Resize(string[] row, int width)
    {
        if (row.Length == width)
        {
            return row;
        }

        var result = new string[width];
        for (var i = 0; i < width; i++)
        {
            result[i] = i < row.Length ? row[i] : string.Empty;
        }

        return result;
    }

    private static List<string[]> ReadRows(string text, CsvOptions options)
    {
        var rows = new List<string[]>();
        var fields = new List<string>();
        var position = 0;
        while (position < text.Length)
        {
            if (options.CommentMarker is { } marker && At(text, position, marker))
            {
                var end = text.AsSpan(position).IndexOf('\n');
                position = end < 0 ? text.Length : position + end + 1;
                continue;
            }

            fields.Clear();
            bool quoted;
            bool terminated;
            while (true)
            {
                quoted = At(text, position, options.Quote);
                fields.Add(quoted ? Quoted(text, ref position, options) : Unquoted(text, ref position, options));
                terminated = position < text.Length && text[position] == '\n';
                if (terminated || position >= text.Length)
                {
                    position++;
                    break;
                }

                position += options.Separator.Length;
            }

            // A row that is one empty unquoted field is blank; after the final newline there is none.
            if (fields.Count > 1 || quoted || fields[0].Length > 0)
            {
                rows.Add([.. fields]);
            }
            else if (terminated)
            {
                rows.Add([]);
            }
        }

        return rows;
    }

    private static bool At(string text, int position, string token) =>
        text.AsSpan(position).StartsWith(token.AsSpan(), StringComparison.Ordinal);

    private static string Unquoted(string text, ref int position, CsvOptions options)
    {
        var start = position;
        while (position < text.Length && text[position] != '\n' && !At(text, position, options.Separator))
        {
            position++;
        }

        var field = text.Substring(start, position - start);
        return options.TrimWhitespace ? field.Trim(Whitespace) : field;
    }

    private static string Quoted(string text, ref int position, CsvOptions options)
    {
        var quote = options.Quote;
        var field = new StringBuilder();
        position += quote.Length;
        while (true)
        {
            var next = text.IndexOf(quote, position, StringComparison.Ordinal);
            if (next < 0)
            {
                throw CsvErrors.Quoting();
            }

            _ = field.Append(text, position, next - position);
            position = next + quote.Length;
            if (!At(text, position, quote))
            {
                break;
            }

            _ = field.Append(quote);
            position += quote.Length;
        }

        return position >= text.Length || text[position] == '\n' || At(text, position, options.Separator)
            ? field.ToString()
            : throw CsvErrors.Quoting();
    }
}
