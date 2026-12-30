namespace NetEvolve.Schemas.XPath.Functions.Csv;

using System;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The options of the CSV functions, read under the option parameter conventions of Functions and Operators 4.0.</summary>
internal sealed class CsvOptions
{
    private static readonly string[] Names =
    [
        "separator",
        "quote-character",
        "comment-marker",
        "trim-whitespace",
        "header",
        "select-columns",
        "trim-rows",
    ];

    /// <summary>Gets the field separator.</summary>
    internal string Separator { get; private set; } = ",";

    /// <summary>Gets the quote character.</summary>
    internal string Quote { get; private set; } = "\"";

    /// <summary>Gets the comment marker, <see langword="null"/> for none.</summary>
    internal string? CommentMarker { get; private set; }

    /// <summary>Gets a value indicating whether whitespace around unquoted fields is removed.</summary>
    internal bool TrimWhitespace { get; private set; }

    /// <summary>Gets a value indicating whether the first row holds the column names.</summary>
    internal bool HeaderRow { get; private set; }

    /// <summary>Gets the column names that the caller supplies.</summary>
    internal string[] ColumnNames { get; private set; } = [];

    /// <summary>Gets the one-based columns to include, empty for all of them.</summary>
    internal long[] SelectColumns { get; private set; } = [];

    /// <summary>Gets a value indicating whether every row gets the width of the first one.</summary>
    internal bool TrimRows { get; private set; }

    /// <summary>Reads the option map of a call.</summary>
    /// <param name="invocation">The call; the option map is the second argument when present.</param>
    /// <returns>The options.</returns>
    /// <exception cref="XPathException">An option is unknown or has the wrong type (XPTY0004), or a delimiter is invalid (FOCV0002).</exception>
    internal static CsvOptions Read(ref XPathFunctionCall invocation)
    {
        var values = Xpath4TextFunction.ReadOptions(ref invocation, 1, Names);
        var context = invocation.Context;
        var options = new CsvOptions();
        if (values[0] is { } separator)
        {
            options.Separator = Character(Convert(separator, XPathItemType.String, Occurrence.ExactlyOne, context));
        }

        if (values[1] is { } quote)
        {
            options.Quote = Character(Convert(quote, XPathItemType.String, Occurrence.ExactlyOne, context));
        }

        if (values[2] is { } comment)
        {
            var marker = Convert(comment, XPathItemType.String, Occurrence.ZeroOrOne, context);
            options.CommentMarker = marker.IsEmpty ? null : Character(marker);
        }

        if (
            options.Separator == options.Quote
            || options.Separator == options.CommentMarker
            || options.Quote == options.CommentMarker
        )
        {
            throw CsvErrors.InvalidOption();
        }

        options.TrimWhitespace = values[3] is { } trim && Flag(trim, context);
        if (values[4] is { } header)
        {
            options.ReadHeader(Convert(header, XPathItemType.AnyAtomic, Occurrence.ZeroOrMore, context));
        }

        if (values[5] is { } select)
        {
            var columns = Convert(select, XPathItemType.Integer, Occurrence.ZeroOrMore, context);
            options.SelectColumns = new long[columns.Count];
            for (var i = 0; i < columns.Count; i++)
            {
                // A column beyond the range of long is beyond every row, so it is an empty field like any other missing one.
                options.SelectColumns[i] = columns[i].TryGetInteger(out var column) ? column : 0;
            }
        }

        options.TrimRows = values[6] is { } trimRows && Flag(trimRows, context);
        return options;
    }

    private void ReadHeader(in XdmSequence header)
    {
        if (header.Count == 1 && header[0].TryGetBoolean(out var flag))
        {
            HeaderRow = flag;
            return;
        }

        ColumnNames = new string[header.Count];
        for (var i = 0; i < header.Count; i++)
        {
            var item = header[i];
            ColumnNames[i] =
                item.TryGetString(out var text) || item.TryGetUntypedAtomic(out text) || item.TryGetAnyUri(out text)
                    ? text!
                    : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }
    }

    private static XdmSequence Convert(
        in XdmSequence value,
        XPathItemType type,
        Occurrence occurrence,
        XPathEvaluationContext context
    ) => FunctionConversion.Convert(in value, new(type, occurrence), context.Annotations, context.Limits, context);

    private static bool Flag(in XdmSequence value, XPathEvaluationContext context) =>
        Convert(in value, XPathItemType.Boolean, Occurrence.ExactlyOne, context)[0].TryGetBoolean(out var flag) && flag;

    // One Unicode character, which may be a surrogate pair, other than the newline that ends a row.
    private static string Character(in XdmSequence value)
    {
        _ = value[0].TryGetString(out var text);
        return
            text is { Length: 1 } && text[0] != '\n' && !char.IsSurrogate(text[0])
            || text is { Length: 2 } && char.IsSurrogatePair(text[0], text[1])
            ? text
            : throw CsvErrors.InvalidOption();
    }
}
