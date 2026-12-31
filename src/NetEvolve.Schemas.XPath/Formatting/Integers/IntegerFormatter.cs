namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using System;
using System.Globalization;
using System.Numerics;
using System.Text;

/// <summary>
/// Writes an integer of any width in the numbering sequence of an <see cref="IntegerPicture"/>: decimal digits with grouping,
/// alphabetic, roman, and words with the ordinal form, in the language of an <see cref="IntegerWords"/> table (English by default).
/// The output does not depend on the culture.
/// </summary>
/// <remarks>
/// Limitations: a value that its sequence cannot show is written as decimal digits, which the specification permits: zero as a letter or
/// a roman numeral, a roman numeral above 3999, and words above the range of the table (the decillions in English, 999 999 999 999 in
/// the other languages). Alphabetic and roman sequences have no ordinal form, so the modifier has no effect there. The variation in
/// parentheses of the modifier (a grammatical gender or case) changes the ending in German and Italian only; elsewhere the ordinals are the masculine default.
/// </remarks>
internal static class IntegerFormatter
{
    private const string Latin = "abcdefghijklmnopqrstuvwxyz";

    private static readonly string[] RomanSymbols =
    [
        "M",
        "CM",
        "D",
        "CD",
        "C",
        "XC",
        "L",
        "XL",
        "X",
        "IX",
        "V",
        "IV",
        "I",
    ];
    private static readonly int[] RomanValues = [1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1];

    /// <summary>Formats a value.</summary>
    /// <param name="value">The value.</param>
    /// <param name="picture">The parsed picture.</param>
    /// <returns>The text; a negative value is the text of its absolute value after a hyphen-minus.</returns>
    public static string Format(BigInteger value, IntegerPicture picture) =>
        Format(value, picture, IntegerWordsRegistry.Default);

    /// <summary>Formats a value with the number words of a language.</summary>
    /// <param name="value">The value.</param>
    /// <param name="picture">The parsed picture.</param>
    /// <param name="words">The number words, which a words sequence and an ordinal modifier use.</param>
    /// <returns>The text; a negative value is the text of its absolute value after a hyphen-minus.</returns>
    public static string Format(BigInteger value, IntegerPicture picture, IntegerWords words)
    {
        var magnitude = BigInteger.Abs(value);
        var text = picture.Sequence == IntegerSequence.Decimal ? null : Sequence(magnitude, picture, words);
        if (text is null)
        {
            text = Decimal(magnitude, picture);
            if (picture.Ordinal && (picture.Sequence == IntegerSequence.Decimal || IsWords(picture.Sequence)))
            {
                text += words.DecimalOrdinal(magnitude);
            }
        }

        return value.Sign < 0 ? $"-{text}" : text;
    }

    private static bool IsWords(IntegerSequence sequence) =>
        sequence is IntegerSequence.WordsLower or IntegerSequence.WordsUpper or IntegerSequence.WordsTitle;

    private static string? Sequence(BigInteger value, IntegerPicture picture, IntegerWords table)
    {
        var sequence = picture.Sequence;
        switch (sequence)
        {
            case IntegerSequence.Alphabet:
                return
                    value.IsZero
                    || (IntegerAlphabets.IsEnumerated(picture.Alphabet!) && value > picture.Alphabet!.Length)
                    ? null
                    : Alphabetic(value, picture.Alphabet!);
            case IntegerSequence.Kanji:
                return value > 9999 ? null : Kanji((int)value);
            case IntegerSequence.AlphaLower:
            case IntegerSequence.AlphaUpper:
                return value.IsZero
                    ? null
                    : Alphabetic(value, sequence == IntegerSequence.AlphaUpper ? Latin.ToUpperInvariant() : Latin);
            case IntegerSequence.RomanLower:
            case IntegerSequence.RomanUpper:
                if (value.IsZero || value > 3999)
                {
                    return null;
                }

                var roman = Roman((int)value);
                return sequence == IntegerSequence.RomanLower ? Lower(roman) : roman;
            default:
                if (value >= table.Limit)
                {
                    return null;
                }

                var words = picture.Ordinal ? table.Ordinal(value, picture.Variation) : table.Cardinal(value);
                return sequence switch
                {
                    IntegerSequence.WordsUpper => string.Join("SS", words.ToUpperInvariant().Split('ß')),
                    IntegerSequence.WordsTitle => Title(words),
                    _ => words,
                };
        }
    }

    private static string Decimal(BigInteger value, IntegerPicture picture)
    {
        var text =
            picture.Radix == 0
                ? value.ToString(CultureInfo.InvariantCulture)
                : InRadix(value, picture.Radix, picture.UpperCaseDigits);
        var digits = text.PadLeft(picture.MinimumDigits, '0');
        var builder = new StringBuilder(digits.Length + 8);
        for (var i = 0; i < digits.Length; i++)
        {
            if (i > 0 && SeparatorBefore(picture, digits.Length - i) is { } separator)
            {
                _ = builder.Append(separator);
            }

            _ = builder.Append(
                picture.ZeroDigit == '0'
                    ? digits[i].ToString()
                    : char.ConvertFromUtf32(picture.ZeroDigit + digits[i] - '0')
            );
        }

        return builder.ToString();
    }

    // The value is not negative; 0 is the one digit 0.
    private static string InRadix(BigInteger value, int radix, bool upperCase)
    {
        var letter = upperCase ? 'A' : 'a';
        var builder = new StringBuilder();
        do
        {
            value = BigInteger.DivRem(value, radix, out var remainder);
            var digit = (int)remainder;
            _ = builder.Append((char)(digit < 10 ? '0' + digit : letter + digit - 10));
        } while (!value.IsZero);

        var chars = builder.ToString().ToCharArray();
        Array.Reverse(chars);
        return new string(chars);
    }

    // The separator written to the left of the digits that have this many digits (the digit itself and the ones to its right).
    private static string? SeparatorBefore(IntegerPicture picture, int digitsFromRight)
    {
        if (picture.RegularInterval > 0)
        {
            return digitsFromRight % picture.RegularInterval == 0 ? picture.Separators[0].Value : null;
        }

        foreach (var pair in picture.Separators)
        {
            if (pair.Key == digitsFromRight)
            {
                return pair.Value;
            }
        }

        return null;
    }

    private static string Alphabetic(BigInteger value, string alphabet)
    {
        var letters = new StringBuilder();
        while (!value.IsZero)
        {
            value = BigInteger.DivRem(value - 1, alphabet.Length, out var remainder);
            _ = letters.Insert(0, alphabet[(int)remainder]);
        }

        return letters.ToString();
    }

    // Zero is a digit, a one before the ten, the hundred, and the thousand is not written (十, 百五十一, 千).
    private static string Kanji(int value)
    {
        const string Digits = "〇一二三四五六七八九";
        if (value < 10)
        {
            return Digits[value].ToString();
        }

        var builder = new StringBuilder();
        var places = new[] { (1000, '千'), (100, '百'), (10, '十') };
        foreach (var (size, mark) in places)
        {
            var digit = value / size % 10;
            if (digit > 0)
            {
                _ = (digit > 1 ? builder.Append(Digits[digit]) : builder).Append(mark);
            }
        }

        return value % 10 > 0 ? builder.Append(Digits[value % 10]).ToString() : builder.ToString();
    }

    private static string Roman(int value)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < RomanValues.Length; i++)
        {
            while (value >= RomanValues[i])
            {
                _ = builder.Append(RomanSymbols[i]);
                value -= RomanValues[i];
            }
        }

        return builder.ToString();
    }

    // The text is ASCII, so the culture never matters.
    private static string Lower(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] is >= 'A' and <= 'Z')
            {
                chars[i] = (char)(chars[i] + 32);
            }
        }

        return new string(chars);
    }

    private static string Title(string words)
    {
        var chars = words.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (i == 0 || chars[i - 1] == ' ' || chars[i - 1] == '-')
            {
                chars[i] = char.ToUpperInvariant(chars[i]);
            }
        }

        return new string(chars);
    }
}
