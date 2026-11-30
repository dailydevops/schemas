namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Numbering;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using NetEvolve.Schemas.XPath.Formatting.Integers;

/// <summary>
/// The <c>format</c> attribute of <c>xsl:number</c> (XSLT 2.0 section 12.3): an optional prefix, format tokens (maximal runs of
/// letters and digits) joined by separators, and an optional suffix. Every token is turned into the picture string of the one integer
/// formatter of the XPath package (<see cref="IntegerFormatter"/>, the formatter of <c>format-integer</c>, XP-35); this class has no
/// second formatter. A token that names no supported sequence is formatted as <c>1</c>. When there are more numbers than tokens, the
/// last token and the separator before it are reused; a format with one token uses <c>.</c> as the separator.
/// </summary>
internal sealed class NumberFormat
{
    private const string DefaultSeparator = ".";
    private readonly string _prefix;
    private readonly string _suffix;
    private readonly IntegerPicture[] _tokens;
    private readonly string[] _separators;

    private NumberFormat(string prefix, string suffix, IntegerPicture[] tokens, string[] separators)
    {
        _prefix = prefix;
        _suffix = suffix;
        _tokens = tokens;
        _separators = separators;
    }

    /// <summary>Parses a format.</summary>
    /// <param name="format">The value of <c>format</c>; an empty string means <c>1</c>.</param>
    /// <param name="groupingSeparator">The value of <c>grouping-separator</c>, or <see langword="null"/>.</param>
    /// <param name="groupingSize">The value of <c>grouping-size</c>, or 0 for none; it is used together with the separator.</param>
    /// <param name="ordinal"><see langword="true"/> for the ordinal form of every number.</param>
    /// <param name="result">The format when the result is <see langword="true"/>.</param>
    /// <param name="problem">The reason when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the format is valid.</returns>
    internal static bool TryParse(
        string format,
        string? groupingSeparator,
        int groupingSize,
        bool ordinal,
        out NumberFormat? result,
        out string? problem
    )
    {
        ArgumentNullException.ThrowIfNull(format);

        result = null;
        problem = null;
        var tokens = new List<IntegerPicture>();
        var separators = new List<string>();
        var prefix = string.Empty;
        var index = 0;
        while (index < format.Length)
        {
            var start = index;
            var alphanumeric = IsAlphanumeric(format, index);
            while (index < format.Length && IsAlphanumeric(format, index) == alphanumeric)
            {
                index += char.IsSurrogatePair(format, index) ? 2 : 1;
            }

            var run = format.Substring(start, index - start);
            if (!alphanumeric)
            {
                // Before the first token it is the prefix; between tokens it is a separator.
                if (tokens.Count == 0)
                {
                    prefix = run;
                }
                else
                {
                    separators.Add(run);
                }

                continue;
            }

            if (!TryParseToken(run, groupingSeparator, groupingSize, ordinal, out var picture, out problem))
            {
                return false;
            }

            tokens.Add(picture!);
        }

        // A separator that no token follows is the suffix.
        var suffix = string.Empty;
        if (tokens.Count > 0 && separators.Count == tokens.Count)
        {
            suffix = separators[separators.Count - 1];
            separators.RemoveAt(separators.Count - 1);
        }

        if (tokens.Count == 0)
        {
            // No token: the whole string is the prefix and the token is 1.
            if (!TryParseToken("1", groupingSeparator, groupingSize, ordinal, out var one, out problem))
            {
                return false;
            }

            tokens.Add(one!);
        }

        result = new NumberFormat(prefix, suffix, [.. tokens], [.. separators]);
        return true;
    }

    /// <summary>Formats a list of numbers.</summary>
    /// <param name="numbers">The numbers.</param>
    /// <returns>The text.</returns>
    internal string Format(IReadOnlyList<BigInteger> numbers)
    {
        ArgumentNullException.ThrowIfNull(numbers);

        var builder = new StringBuilder(_prefix);
        for (var i = 0; i < numbers.Count; i++)
        {
            if (i > 0)
            {
                _ = builder.Append(
                    i - 1 < _separators.Length ? _separators[i - 1]
                    : _separators.Length > 0 ? _separators[_separators.Length - 1]
                    : DefaultSeparator
                );
            }

            _ = builder.Append(IntegerFormatter.Format(numbers[i], _tokens[Math.Min(i, _tokens.Length - 1)]));
        }

        return builder.Append(_suffix).ToString();
    }

    private static bool TryParseToken(
        string token,
        string? groupingSeparator,
        int groupingSize,
        bool ordinal,
        out IntegerPicture? picture,
        out string? problem
    )
    {
        var modifier = ordinal ? ";o" : string.Empty;
        var grouped = IsDecimalDigits(token) && groupingSeparator is { Length: > 0 } && groupingSize > 0;
        var text = grouped ? Group(token, groupingSeparator!, groupingSize) : token;
        if (IntegerPicture.TryParse(text + modifier, out picture, out problem))
        {
            return true;
        }

        if (grouped)
        {
            problem = "The grouping-separator and grouping-size attributes of xsl:number are not valid: " + problem;
            return false;
        }

        // A token that is not a supported sequence is formatted as 1.
        return IntegerPicture.TryParse("1" + modifier, out picture, out problem);
    }

    // The token digits are mandatory; optional digit signs make room for the first separator, which the picture then repeats.
    private static string Group(string digits, string separator, int size)
    {
        var count = 0;
        for (var i = 0; i < digits.Length; i += char.IsSurrogatePair(digits, i) ? 2 : 1)
        {
            count++;
        }

        var position = Math.Max(count, size + 1);
        var builder = new StringBuilder();
        for (var i = position - count; i > 0; i--)
        {
            _ = builder.Append('#');
            if (--position % size == 0)
            {
                _ = builder.Append(separator);
            }
        }

        for (var i = 0; i < digits.Length; i += char.IsSurrogatePair(digits, i) ? 2 : 1)
        {
            _ = builder.Append(digits, i, char.IsSurrogatePair(digits, i) ? 2 : 1);
            if (--position > 0 && position % size == 0)
            {
                _ = builder.Append(separator);
            }
        }

        return builder.ToString();
    }

    private static bool IsDecimalDigits(string token)
    {
        for (var i = 0; i < token.Length; i += char.IsSurrogatePair(token, i) ? 2 : 1)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(token, i) != UnicodeCategory.DecimalDigitNumber)
            {
                return false;
            }
        }

        return token.Length > 0;
    }

    private static bool IsAlphanumeric(string text, int index) =>
        CharUnicodeInfo.GetUnicodeCategory(text, index)
            is UnicodeCategory.UppercaseLetter
                or UnicodeCategory.LowercaseLetter
                or UnicodeCategory.TitlecaseLetter
                or UnicodeCategory.ModifierLetter
                or UnicodeCategory.OtherLetter
                or UnicodeCategory.DecimalDigitNumber
                or UnicodeCategory.LetterNumber
                or UnicodeCategory.OtherNumber;
}
