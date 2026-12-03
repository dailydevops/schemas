namespace NetEvolve.Schemas.XPath.Formatting.Numbers;

using System;
using NetEvolve.Schemas.Xml.Text.Unicode;
using NetEvolve.Schemas.XPath.Abstractions;

/// <summary>
/// An immutable, validated decimal format: every property of the decimal format of Functions and Operators 3.1 (4.7.1) and of
/// <c>xsl:decimal-format</c> (XSLT 2.0, 16.4.1). It is built from the mutable <see cref="XPathDecimalFormat"/> a host supplies, so that
/// the picture parser and the formatter read values that cannot change during a call.
/// </summary>
/// <remarks>
/// A property that is a character holds one Unicode code point, which a host writes as a string of one UTF-16 code unit or a surrogate
/// pair; the model holds the code point as an <see cref="int"/>. The category check of the zero digit uses the Unicode version pinned by
/// the Xml package, so it is the same on every target framework.
/// </remarks>
internal sealed class DecimalFormatModel
{
    private const int DigitFamilySize = 10;

    private DecimalFormatModel(XPathDecimalFormat source)
    {
        DecimalSeparator = char.ConvertToUtf32(source.DecimalSeparator, 0);
        GroupingSeparator = char.ConvertToUtf32(source.GroupingSeparator, 0);
        ExponentSeparator = char.ConvertToUtf32(source.ExponentSeparator, 0);
        MinusSign = char.ConvertToUtf32(source.MinusSign, 0);
        MinusSignText = source.MinusSign;
        Percent = char.ConvertToUtf32(source.Percent, 0);
        PerMille = char.ConvertToUtf32(source.PerMille, 0);
        ZeroDigit = char.ConvertToUtf32(source.ZeroDigit, 0);
        Digit = char.ConvertToUtf32(source.Digit, 0);
        PatternSeparator = char.ConvertToUtf32(source.PatternSeparator, 0);
        PatternSeparatorText = source.PatternSeparator;
        Infinity = source.Infinity;
        NaN = source.NaN;
    }

    /// <summary>Gets the default format: the properties of <see cref="XPathDecimalFormat"/> with its defaults.</summary>
    public static DecimalFormatModel Default { get; } = new(new XPathDecimalFormat());

    /// <summary>Gets the decimal separator.</summary>
    public int DecimalSeparator { get; }

    /// <summary>Gets the grouping separator.</summary>
    public int GroupingSeparator { get; }

    /// <summary>Gets the exponent separator; the XSLT 2.0 rules do not read it.</summary>
    public int ExponentSeparator { get; }

    /// <summary>Gets the minus sign.</summary>
    public int MinusSign { get; }

    /// <summary>Gets the percent sign.</summary>
    public int Percent { get; }

    /// <summary>Gets the per-mille sign.</summary>
    public int PerMille { get; }

    /// <summary>Gets the zero digit, the first character of the decimal digit family, as a code point.</summary>
    public int ZeroDigit { get; }

    /// <summary>Gets the optional digit sign of a picture.</summary>
    public int Digit { get; }

    /// <summary>Gets the pattern separator.</summary>
    public int PatternSeparator { get; }

    /// <summary>Gets the pattern separator as the string of one code point, one or two UTF-16 code units.</summary>
    public string PatternSeparatorText { get; }

    /// <summary>Gets the minus sign as the string of one code point, one or two UTF-16 code units.</summary>
    public string MinusSignText { get; }

    /// <summary>Gets the string of positive and negative infinity.</summary>
    public string Infinity { get; }

    /// <summary>Gets the string of not-a-number.</summary>
    public string NaN { get; }

    /// <summary>Validates a decimal format and snapshots it.</summary>
    /// <param name="format">The format a host supplied.</param>
    /// <param name="rules">The rule set that reads the pictures of the format: it decides which properties have to differ.</param>
    /// <param name="model">The immutable format, <see langword="null"/> when the format is not valid.</param>
    /// <param name="problem">The reason, <see langword="null"/> when the format is valid.</param>
    /// <returns><see langword="true"/> when the format is valid.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="format"/> is <see langword="null"/>.</exception>
    public static bool TryCreate(
        XPathDecimalFormat format,
        NumberPictureRules rules,
        out DecimalFormatModel? model,
        out string? problem
    )
    {
        ArgumentNullException.ThrowIfNull(format);

        model = null;
        if (format.Infinity is null || format.NaN is null)
        {
            problem = "The infinity and NaN properties of a decimal format must be strings.";
            return false;
        }

        if (!AreCodePoints(format, out problem))
        {
            return false;
        }

        if (!IsZeroDigit(char.ConvertToUtf32(format.ZeroDigit, 0)))
        {
            problem =
                "The zero-digit property of a decimal format must be a character of category Nd with the digit value zero.";
            return false;
        }

        if (!AreDistinct(format, rules))
        {
            problem =
                "The decimal-separator, grouping-separator, percent, per-mille, zero-digit, digit, and pattern-separator properties"
                + (
                    rules == NumberPictureRules.Xpath31
                        ? " (and the exponent-separator and the digit family)"
                        : string.Empty
                )
                + " of a decimal format must have distinct values.";
            return false;
        }

        problem = null;
        model = new DecimalFormatModel(format);
        return true;
    }

    // The ten digits of a family follow each other in the code space and the zero is the first: the character before it is no digit
    // of the family, and the last one is (the pinned Unicode tables only, never the digit value that the running .NET knows).
    private static bool IsZeroDigit(int candidate) =>
        UnicodeTables.GetCategory(candidate) == UnicodeGeneralCategory.Nd
        && UnicodeTables.GetCategory(candidate - 1) != UnicodeGeneralCategory.Nd
        && UnicodeTables.GetCategory(candidate + DigitFamilySize - 1) == UnicodeGeneralCategory.Nd;

    private static bool AreCodePoints(XPathDecimalFormat format, out string? problem)
    {
        (string Name, string? Value)[] properties =
        [
            ("decimal-separator", format.DecimalSeparator),
            ("grouping-separator", format.GroupingSeparator),
            ("exponent-separator", format.ExponentSeparator),
            ("minus-sign", format.MinusSign),
            ("percent", format.Percent),
            ("per-mille", format.PerMille),
            ("zero-digit", format.ZeroDigit),
            ("digit", format.Digit),
            ("pattern-separator", format.PatternSeparator),
        ];
        foreach (var (name, value) in properties)
        {
            if (!IsCodePoint(value))
            {
                problem = $"The {name} property of a decimal format must be exactly one Unicode code point.";
                return false;
            }
        }

        problem = null;
        return true;
    }

    // One code point: a single code unit that is no surrogate, or a high surrogate followed by a low one.
    private static bool IsCodePoint(string? value) =>
        value is { Length: 1 }
            ? !char.IsSurrogate(value[0])
            : value is { Length: 2 } && char.IsHighSurrogate(value[0]) && char.IsLowSurrogate(value[1]);

    private static bool AreDistinct(XPathDecimalFormat format, NumberPictureRules rules)
    {
        var xpath31 = rules == NumberPictureRules.Xpath31;
        var zeroDigit = char.ConvertToUtf32(format.ZeroDigit, 0);
        var count = xpath31 ? 7 : 6;
        Span<int> characters = stackalloc int[7];
        characters[0] = char.ConvertToUtf32(format.DecimalSeparator, 0);
        characters[1] = char.ConvertToUtf32(format.GroupingSeparator, 0);
        characters[2] = char.ConvertToUtf32(format.Percent, 0);
        characters[3] = char.ConvertToUtf32(format.PerMille, 0);
        characters[4] = char.ConvertToUtf32(format.Digit, 0);
        characters[5] = char.ConvertToUtf32(format.PatternSeparator, 0);
        characters[6] = char.ConvertToUtf32(format.ExponentSeparator, 0);

        for (var i = 0; i < count; i++)
        {
            // The zero digit is one character of the family, and under the 3.1 rules none of the others may be any of the ten.
            var inFamily = xpath31
                ? characters[i] >= zeroDigit && characters[i] < zeroDigit + DigitFamilySize
                : characters[i] == zeroDigit;
            if (inFamily)
            {
                return false;
            }

            for (var j = i + 1; j < count; j++)
            {
                if (characters[i] == characters[j])
                {
                    return false;
                }
            }
        }

        return true;
    }
}
