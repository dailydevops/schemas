namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Text.Unicode;

/// <summary>
/// A parsed picture string of <c>format-integer</c> (Functions and Operators 3.1, 4.6.1): a primary format token and an optional
/// modifier after the last semicolon. The parser is a separate component so that the date and time formatting can reuse it.
/// </summary>
/// <remarks>
/// Limitations: a token that names no supported sequence is read as <c>1</c>, which the specification permits; the variation in
/// parentheses of the modifier is checked and kept for the ordinal words, and the alphabetic and traditional markers have no effect.
/// </remarks>
internal sealed class IntegerPicture
{
    private IntegerPicture(IntegerSequence sequence, bool ordinal, string? alphabet = null, string? variation = null)
    {
        Sequence = sequence;
        Ordinal = ordinal;
        Alphabet = alphabet;
        Variation = variation;
    }

    /// <summary>Gets the variation in parentheses of the ordinal modifier, <see langword="null"/> when there is none.</summary>
    public string? Variation { get; }

    /// <summary>Gets the letters of a further alphabetic sequence, <see langword="null"/> for any other sequence.</summary>
    public string? Alphabet { get; }

    /// <summary>Gets the numbering sequence.</summary>
    public IntegerSequence Sequence { get; }

    /// <summary>Gets a value indicating whether the modifier asks for the ordinal form.</summary>
    public bool Ordinal { get; }

    /// <summary>Gets the radix of a radix pattern of XPath 4.0 (2 to 36), 0 for any other picture.</summary>
    public int Radix { get; private set; }

    /// <summary>Gets a value indicating whether a radix pattern writes the letter digits in upper case.</summary>
    public bool UpperCaseDigits { get; private set; }

    /// <summary>Gets the code point of the zero digit of a decimal pattern.</summary>
    public int ZeroDigit { get; private set; } = '0';

    /// <summary>Gets the number of mandatory digit signs of a decimal pattern: the minimum width.</summary>
    public int MinimumDigits { get; internal set; } = 1;

    /// <summary>Gets the number of digit signs of a decimal pattern, mandatory and optional ones.</summary>
    public int DigitSigns { get; private set; } = 1;

    /// <summary>Gets the grouping separators of a decimal pattern as pairs of the position counted from the right and the separator.</summary>
    public IReadOnlyList<KeyValuePair<int, string>> Separators { get; private set; } =
        Array.Empty<KeyValuePair<int, string>>();

    /// <summary>Gets the interval of a regular grouping, or 0 when the separators are irregular or absent.</summary>
    public int RegularInterval { get; private set; }

    /// <summary>Parses a picture string.</summary>
    /// <param name="picture">The picture string.</param>
    /// <param name="result">The picture, <see langword="null"/> when the string is not valid.</param>
    /// <param name="problem">The rule that is broken, <see langword="null"/> when the string is valid.</param>
    /// <returns><see langword="true"/> when the string is valid.</returns>
    public static bool TryParse(string picture, out IntegerPicture? result, out string? problem)
    {
        var semicolon = picture.AsSpan().LastIndexOf(';');
        return semicolon < 0
            ? TryParse(picture, ReadOnlySpan<char>.Empty, out result, out problem)
            : TryParse(picture.Substring(0, semicolon), picture.AsSpan(semicolon + 1), out result, out problem);
    }

    /// <summary>
    /// Parses a picture string of XPath 4.0 (Functions and Operators 4.0, 4.6): as <see cref="TryParse(string, out IntegerPicture?, out string?)"/>,
    /// and a primary format token may be a radix (2 to 36), a circumflex, and a pattern of <c>x</c> or <c>X</c> digit signs. A circumflex
    /// without such a radix and digit sign is a grouping separator, as before.
    /// </summary>
    /// <param name="picture">The picture string.</param>
    /// <param name="result">The picture, <see langword="null"/> when the string is not valid.</param>
    /// <param name="problem">The rule that is broken, <see langword="null"/> when the string is valid.</param>
    /// <returns><see langword="true"/> when the string is valid.</returns>
    public static bool TryParseWithRadix(string picture, out IntegerPicture? result, out string? problem)
    {
        var semicolon = picture.AsSpan().LastIndexOf(';');
        var token = semicolon < 0 ? picture : picture.Substring(0, semicolon);
        var caret = token.AsSpan().IndexOf('^');
        var radix = caret < 0 ? 0 : ReadRadix(token.AsSpan(0, caret));
        if (radix == 0 || token.AsSpan(caret + 1).IndexOfAny('x', 'X') < 0)
        {
            return TryParse(picture, out result, out problem);
        }

        var modifier = semicolon < 0 ? ReadOnlySpan<char>.Empty : picture.AsSpan(semicolon + 1);
        if (!TryParseModifier(modifier, out var ordinal, out _))
        {
            result = null;
            problem = $"The format modifier '{modifier.ToString()}' is not valid.";
            return false;
        }

        return TryParseDecimal(token.Substring(caret + 1), ordinal, radix, out result, out problem);
    }

    // ASCII digits without a leading zero that spell 2 to 36; 0 for any other text.
    private static int ReadRadix(ReadOnlySpan<char> text)
    {
        if (text.Length is 0 or > 2 || text[0] == '0')
        {
            return 0;
        }

        var radix = 0;
        foreach (var c in text)
        {
            if (c is < '0' or > '9')
            {
                return 0;
            }

            radix = (radix * 10) + (c - '0');
        }

        return radix is >= 2 and <= 36 ? radix : 0;
    }

    /// <summary>Parses a primary format token and a format modifier that are already split, as <see cref="TryParse(string, out IntegerPicture?, out string?)"/> does at the last semicolon.</summary>
    /// <param name="token">The primary format token.</param>
    /// <param name="modifier">The format modifier, empty when there is none.</param>
    /// <param name="result">The picture, <see langword="null"/> when the token or the modifier is not valid.</param>
    /// <param name="problem">The rule that is broken, <see langword="null"/> when both are valid.</param>
    /// <returns><see langword="true"/> when the token and the modifier are valid.</returns>
    public static bool TryParse(
        string token,
        ReadOnlySpan<char> modifier,
        out IntegerPicture? result,
        out string? problem
    )
    {
        result = null;
        if (token.Length == 0)
        {
            problem = "The primary format token of the picture string is empty.";
            return false;
        }

        if (!TryParseModifier(modifier, out var ordinal, out var variation))
        {
            problem = $"The format modifier '{modifier.ToString()}' is not valid.";
            return false;
        }

        if (HasDecimalDigit(token))
        {
            return TryParseDecimal(token, ordinal, 0, out result, out problem);
        }

        problem = null;
        if (IntegerAlphabets.Find(token) is { } alphabet)
        {
            result = new IntegerPicture(IntegerSequence.Alphabet, ordinal, alphabet, variation);
            return true;
        }

        result = new IntegerPicture(
            token switch
            {
                "a" => IntegerSequence.AlphaLower,
                "A" => IntegerSequence.AlphaUpper,
                "i" => IntegerSequence.RomanLower,
                "I" => IntegerSequence.RomanUpper,
                "w" => IntegerSequence.WordsLower,
                "W" => IntegerSequence.WordsUpper,
                "Ww" => IntegerSequence.WordsTitle,
                "一" => IntegerSequence.Kanji,
                _ => IntegerSequence.Decimal,
            },
            ordinal,
            variation: variation
        );
        return true;
    }

    // The modifier matches ^([co](\(.+\))?)?[at]?$.
    private static bool TryParseModifier(ReadOnlySpan<char> modifier, out bool ordinal, out string? variation)
    {
        variation = null;
        var rest = modifier;
        ordinal = rest.Length > 0 && rest[0] == 'o';
        if (rest.Length > 0 && (rest[0] == 'c' || rest[0] == 'o'))
        {
            rest = rest.Slice(1);
            if (rest.Length > 0 && rest[0] == '(')
            {
                if (rest[rest.Length - 1] is 'a' or 't')
                {
                    var trimmed = rest.Slice(0, rest.Length - 1);
                    if (trimmed[trimmed.Length - 1] == ')')
                    {
                        rest = trimmed;
                    }
                }

                if (rest.Length < 3 || rest[rest.Length - 1] != ')')
                {
                    return false;
                }

                variation = rest.Slice(1, rest.Length - 2).ToString();
                return true;
            }
        }

        return rest.Length == 0 || rest.SequenceEqual("a".AsSpan()) || rest.SequenceEqual("t".AsSpan());
    }

    private static bool HasDecimalDigit(string token)
    {
        for (var i = 0; i < token.Length; i += char.IsHighSurrogate(token, i) ? 2 : 1)
        {
            if (FormatUnicode.CategoryAt(token, i) == UnicodeGeneralCategory.Nd)
            {
                return true;
            }
        }

        return false;
    }

    // With a radix the mandatory digit signs are x or X, and a decimal digit is no digit sign.
    private static bool TryParseDecimal(
        string token,
        bool ordinal,
        int radix,
        out IntegerPicture? result,
        out string? problem
    )
    {
        result = null;
        var zero = -1;
        var mandatory = 0;
        var digits = 0;
        var previousSeparator = true; // a separator may not start the pattern
        var separators = new List<KeyValuePair<int, string>>();

        for (var i = 0; i < token.Length; i += char.IsHighSurrogate(token, i) ? 2 : 1)
        {
            var length = char.IsHighSurrogate(token, i) ? 2 : 1;
            var category = FormatUnicode.CategoryAt(token, i);
            if (radix != 0 && token[i] is 'x' or 'X')
            {
                if (zero >= 0 && zero != token[i])
                {
                    problem = "The picture string mixes the digit signs x and X.";
                    return false;
                }

                zero = token[i];
                mandatory++;
                digits++;
                previousSeparator = false;
            }
            else if (radix == 0 && category == UnicodeGeneralCategory.Nd)
            {
                _ = FormatUnicode.TryGetDecimalDigitZero(FormatUnicode.CodePointAt(token, i), out var familyZero);
                if (zero >= 0 && familyZero != zero)
                {
                    problem = "The mandatory digit signs of the picture string are from different digit families.";
                    return false;
                }

                zero = familyZero;
                mandatory++;
                digits++;
                previousSeparator = false;
            }
            else if (token[i] == '#')
            {
                if (mandatory > 0)
                {
                    problem = "An optional digit sign follows a mandatory digit sign in the picture string.";
                    return false;
                }

                digits++;
                previousSeparator = false;
            }
            else if (FormatUnicode.IsAlphanumeric(category) || category == UnicodeGeneralCategory.Nd)
            {
                problem = "The picture string mixes digits with letters or other numbers.";
                return false;
            }
            else
            {
                if (previousSeparator)
                {
                    problem = "A grouping separator starts the picture string or follows another one.";
                    return false;
                }

                separators.Add(new KeyValuePair<int, string>(digits, token.Substring(i, length)));
                previousSeparator = true;
            }
        }

        if (previousSeparator)
        {
            problem = "A grouping separator ends the picture string.";
            return false;
        }

        if (mandatory == 0)
        {
            problem = "The picture string has no mandatory digit sign.";
            return false;
        }

        // Counted from the right.
        var fromRight = new List<KeyValuePair<int, string>>(separators.Count);
        for (var i = separators.Count - 1; i >= 0; i--)
        {
            fromRight.Add(new KeyValuePair<int, string>(digits - separators[i].Key, separators[i].Value));
        }

        problem = null;
        result = new IntegerPicture(IntegerSequence.Decimal, ordinal)
        {
            Radix = radix,
            UpperCaseDigits = zero == 'X',
            ZeroDigit = radix == 0 ? zero : '0',
            MinimumDigits = mandatory,
            DigitSigns = digits,
            Separators = fromRight,
            RegularInterval = ComputeInterval(fromRight, digits),
        };
        return true;
    }

    // Regular: one separator character at N, 2N, ... kN, and no multiple of N below the digit count lacks one.
    private static int ComputeInterval(List<KeyValuePair<int, string>> separators, int digits)
    {
        if (separators.Count == 0)
        {
            return 0;
        }

        var interval = separators[0].Key;
        for (var i = 0; i < separators.Count; i++)
        {
            if (separators[i].Key != (i + 1) * interval || separators[i].Value != separators[0].Value)
            {
                return 0;
            }
        }

        return (digits - 1) / interval == separators.Count ? interval : 0;
    }
}
