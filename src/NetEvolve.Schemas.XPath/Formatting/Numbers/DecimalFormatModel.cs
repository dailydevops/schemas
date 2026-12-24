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

    private DecimalFormatModel(XPathDecimalFormat source, NumberPictureRules rules)
    {
        var markers = rules == NumberPictureRules.Xpath40;
        DecimalSeparator = ReadMarker(source.DecimalSeparator, markers, out var decimalText);
        DecimalSeparatorText = decimalText;
        GroupingSeparator = ReadMarker(source.GroupingSeparator, markers, out var groupingText);
        GroupingSeparatorText = groupingText;
        ExponentSeparator = ReadMarker(source.ExponentSeparator, markers, out var exponentText);
        ExponentSeparatorText = exponentText;
        Percent = ReadMarker(source.Percent, markers, out var percentText);
        PercentText = percentText;
        PerMille = ReadMarker(source.PerMille, markers, out var perMilleText);
        PerMilleText = perMilleText;
        MinusSign = char.ConvertToUtf32(source.MinusSign, 0);
        MinusSignText = source.MinusSign;
        ZeroDigit = char.ConvertToUtf32(source.ZeroDigit, 0);
        Digit = char.ConvertToUtf32(source.Digit, 0);
        PatternSeparator = char.ConvertToUtf32(source.PatternSeparator, 0);
        PatternSeparatorText = source.PatternSeparator;
        Infinity = source.Infinity;
        NaN = source.NaN;
        HasRenditions =
            !string.Equals(PercentText, char.ConvertFromUtf32(Percent), StringComparison.Ordinal)
            || !string.Equals(PerMilleText, char.ConvertFromUtf32(PerMille), StringComparison.Ordinal);
    }

    /// <summary>Gets the default format: the properties of <see cref="XPathDecimalFormat"/> with its defaults.</summary>
    public static DecimalFormatModel Default { get; } = new(new XPathDecimalFormat(), NumberPictureRules.Xslt20);

    /// <summary>Gets the decimal separator.</summary>
    public int DecimalSeparator { get; }

    /// <summary>Gets the grouping separator.</summary>
    public int GroupingSeparator { get; }

    /// <summary>Gets the exponent separator; the XSLT 2.0 rules do not read it.</summary>
    public int ExponentSeparator { get; }

    /// <summary>Gets the string that the result shows for the decimal separator: the character itself, or the rendition of <c>m:r</c>.</summary>
    public string DecimalSeparatorText { get; }

    /// <summary>Gets the string that the result shows for the grouping separator.</summary>
    public string GroupingSeparatorText { get; }

    /// <summary>Gets the string that the result shows for the exponent separator.</summary>
    public string ExponentSeparatorText { get; }

    /// <summary>Gets the string that the result shows for the percent sign.</summary>
    public string PercentText { get; }

    /// <summary>Gets the string that the result shows for the per-mille sign.</summary>
    public string PerMilleText { get; }

    /// <summary>Gets a value indicating whether the percent or per-mille sign has a rendition that differs from its marker.</summary>
    public bool HasRenditions { get; }

    /// <summary>Gets the first code point of the minus sign; the formatter writes <see cref="MinusSignText"/>.</summary>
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

    /// <summary>Gets the minus sign: one code point, or any string under the XPath 4.0 rules.</summary>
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

        if (!AreCodePoints(format, rules, out problem))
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
                    rules != NumberPictureRules.Xslt20
                        ? " (and the exponent-separator and the digit family)"
                        : string.Empty
                )
                + " of a decimal format must have distinct values.";
            return false;
        }

        problem = null;
        model = new DecimalFormatModel(format, rules);
        return true;
    }

    // The ten digits of a family follow each other in the code space and the zero is the first: the character before it is no digit
    // of the family, and the last one is (the pinned Unicode tables only, never the digit value that the running .NET knows).
    private static bool IsZeroDigit(int candidate) =>
        UnicodeTables.GetCategory(candidate) == UnicodeGeneralCategory.Nd
        && UnicodeTables.GetCategory(candidate - 1) != UnicodeGeneralCategory.Nd
        && UnicodeTables.GetCategory(candidate + DigitFamilySize - 1) == UnicodeGeneralCategory.Nd;

    private static bool AreCodePoints(XPathDecimalFormat format, NumberPictureRules rules, out string? problem)
    {
        var markers = rules == NumberPictureRules.Xpath40;
        (string Name, string? Value, bool Marker)[] properties =
        [
            ("decimal-separator", format.DecimalSeparator, markers),
            ("grouping-separator", format.GroupingSeparator, markers),
            ("exponent-separator", format.ExponentSeparator, markers),
            ("percent", format.Percent, markers),
            ("per-mille", format.PerMille, markers),
            ("zero-digit", format.ZeroDigit, false),
            ("digit", format.Digit, false),
            ("pattern-separator", format.PatternSeparator, false),
        ];
        foreach (var (name, value, marker) in properties)
        {
            if (marker ? !IsMarkerForm(value) : !IsCodePoint(value))
            {
                problem = marker
                    ? $"The {name} property of a decimal format must be one Unicode code point, or a marker, a colon, and a rendition (m:r)."
                    : $"The {name} property of a decimal format must be exactly one Unicode code point.";
                return false;
            }
        }

        // The minus sign is a string under the XPath 4.0 rules, and a code point under the others.
        if (markers ? string.IsNullOrEmpty(format.MinusSign) : !IsCodePoint(format.MinusSign))
        {
            problem = markers
                ? "The minus-sign property of a decimal format must be a string that is not empty."
                : "The minus-sign property of a decimal format must be exactly one Unicode code point.";
            return false;
        }

        problem = null;
        return true;
    }

    // One code point: a single code unit that is no surrogate, or a high surrogate followed by a low one.
    private static bool IsCodePoint(string? value) =>
        value is { Length: 1 }
            ? !char.IsSurrogate(value[0])
            : value is { Length: 2 } && char.IsHighSurrogate(value[0]) && char.IsLowSurrogate(value[1]);

    /// <summary>Tells whether a value has the form of the XPath 4.0 rules for a separator, percent, or per-mille property.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> for one code point, or for a code point (the marker), a colon, and a rendition of any length.</returns>
    // The XPath 4.0 form: one code point, or a code point (the marker), a colon, and a rendition of any length. ':' alone is a marker.
    public static bool IsMarkerForm(string? value)
    {
        if (IsCodePoint(value))
        {
            return true;
        }

        var markerLength = MarkerLength(value);
        return markerLength > 0 && value!.Length > markerLength && value[markerLength] == ':';
    }

    // The length of the leading code point of a text in code units, zero when it starts with no code point.
    private static int MarkerLength(string? value) =>
        value is null || value.Length == 0 ? 0
        : char.IsHighSurrogate(value[0]) ? (value.Length > 1 && char.IsLowSurrogate(value[1]) ? 2 : 0)
        : char.IsLowSurrogate(value[0]) ? 0
        : 1;

    // Reads a property that passed IsMarkerForm: the marker as a code point, and the string that the result shows for it.
    private static int ReadMarker(string value, bool markers, out string rendition)
    {
        var marker = char.ConvertToUtf32(value, 0);
        var length = MarkerLength(value);
        rendition = markers && value.Length > length ? value.Substring(length + 1) : value;
        return marker;
    }

    private static bool AreDistinct(XPathDecimalFormat format, NumberPictureRules rules)
    {
        var xpath31 = rules != NumberPictureRules.Xslt20;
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
