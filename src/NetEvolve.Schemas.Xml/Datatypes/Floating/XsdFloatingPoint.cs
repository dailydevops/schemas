namespace NetEvolve.Schemas.Xml.Datatypes.Floating;

using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;

/// <summary>Framework-independent parsing and canonical output of <c>xs:float</c> and <c>xs:double</c> (XSD 1.1 Part 2, sections 3.3.4 and 3.3.5).</summary>
/// <remarks>
/// Parsing is correctly rounded (ties to even) and overflow becomes infinity, and it never allocates. A form with at most 19 significant
/// digits is rounded in 64-bit arithmetic or, outside the exact window, in stack buffers; a form with more digits keeps its first 800
/// significant digits plus a sticky bit and is rounded in stack buffers sized from the digit count and the exponent. Limitations: the
/// mantissa follows the lexical rules of <see cref="XsdDecimal"/> and is capped at <see cref="XsdDecimal.DefaultMaxDigits"/> digits (DT0010); an exponent beyond
/// 1,000,000 saturates, which cannot change the result because it lies far outside the range of both types. The canonical form is the
/// shortest decimal string that round-trips, and of the shortest candidates the one nearest to the value.
/// </remarks>
public static class XsdFloatingPoint
{
    private const int ExponentCap = 1_000_000;

    /// <summary>Parses an <c>xs:double</c> lexical form.</summary>
    /// <param name="lexical">The whitespace-normalized lexical form.</param>
    /// <param name="version">The XSD version whose lexical rules apply.</param>
    /// <returns>The value or the error with its offset.</returns>
    public static ParseResult<double> ParseDouble(ReadOnlySpan<char> lexical, XsdVersion version)
    {
        var error = Parse(lexical, version, false, out var value, out var offset);
        return error == DatatypeError.None ? new ParseResult<double>(value) : new ParseResult<double>(error, offset);
    }

    /// <summary>Parses an <c>xs:float</c> lexical form.</summary>
    /// <param name="lexical">The whitespace-normalized lexical form.</param>
    /// <param name="version">The XSD version whose lexical rules apply.</param>
    /// <returns>The value or the error with its offset.</returns>
    public static ParseResult<float> ParseSingle(ReadOnlySpan<char> lexical, XsdVersion version)
    {
        var error = Parse(lexical, version, true, out var value, out var offset);
        return error == DatatypeError.None
            ? new ParseResult<float>((float)value)
            : new ParseResult<float>(error, offset);
    }

    /// <summary>Gets the canonical form of a double.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The canonical form.</returns>
    public static string ToCanonicalString(double value) => Format(value, false);

    /// <summary>Gets the canonical form of a float.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The canonical form.</returns>
    public static string ToCanonicalString(float value) => Format(value, true);

    // For a float the value is the exactly equal double.
    internal static DatatypeError Parse(
        ReadOnlySpan<char> lexical,
        XsdVersion version,
        bool single,
        out double value,
        out int offset
    )
    {
        value = 0;
        offset = 0;
        if (lexical.SequenceEqual("NaN".AsSpan()))
        {
            value = double.NaN;
            return DatatypeError.None;
        }

        if (
            lexical.SequenceEqual("INF".AsSpan())
            || (version == XsdVersion.V11 && lexical.SequenceEqual("+INF".AsSpan()))
        )
        {
            value = double.PositiveInfinity;
            return DatatypeError.None;
        }

        if (lexical.SequenceEqual("-INF".AsSpan()))
        {
            value = double.NegativeInfinity;
            return DatatypeError.None;
        }

        if (lexical.SequenceEqual("+INF".AsSpan()))
        {
            return DatatypeError.InvalidLexicalForm;
        }

        var split = lexical.IndexOfAny('e', 'E');
        var mantissa = split < 0 ? lexical : lexical.Slice(0, split);
        var scanError = FloatDigitScanner.Scan(mantissa, out var scan, out offset);
        if (scanError != DatatypeError.None)
        {
            return scanError;
        }

        var exponent = 0;
        if (split >= 0)
        {
            var error = ParseExponent(lexical, split + 1, out exponent, out offset);
            if (error != DatatypeError.None)
            {
                return error;
            }
        }

#if NET
        if (scan.First >= 0)
        {
            if (TryMagnitudeFast(mantissa, scan, exponent, single, out var fast))
            {
                value = scan.Negative ? -fast : fast;
            }
            else
            {
                // The form passed the XSD scan: a plain signed decimal with an optional exponent. The runtime parser is
                // correctly rounded (ties to even) since .NET Core 3.0; a float is rounded once, to 24 bits.
                const NumberStyles Style =
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent;
                value = single
                    ? float.Parse(lexical, Style, CultureInfo.InvariantCulture)
                    : double.Parse(lexical, Style, CultureInfo.InvariantCulture);
            }

            return DatatypeError.None;
        }
#endif
        var magnitude = Magnitude(mantissa, scan, exponent, single);
        value = scan.Negative ? -magnitude : magnitude;
        return DatatypeError.None;
    }

#if NET
    private static bool TryMagnitudeFast(
        ReadOnlySpan<char> mantissa,
        in FloatDigitScan scan,
        int exponent,
        bool single,
        out double magnitude
    )
    {
        magnitude = 0;
        if (scan.Significant > FloatDigitScanner.InlineDigits)
        {
            return false;
        }

        var inline = FloatDigitScanner.Inline(mantissa, scan);
        var scaleExponent = exponent - scan.Scale;

        // A double outside the 64-bit window is rounded with a 192-bit product before the runtime parser is asked.
        return BinaryFloat.TryRound(inline, scaleExponent, single, out magnitude)
            || (!single && WideRangeBinaryFloat.TryRound(inline, scaleExponent, out magnitude));
    }
#endif

    private static double Magnitude(ReadOnlySpan<char> mantissa, in FloatDigitScan scan, int exponent, bool single)
    {
        if (scan.First < 0)
        {
            return 0.0;
        }

        if (scan.Significant > FloatDigitScanner.InlineDigits)
        {
            return MagnitudeOfLongForm(mantissa, scan, exponent, single);
        }

        var inline = FloatDigitScanner.Inline(mantissa, scan);
        var scaleExponent = exponent - scan.Scale;
        return BinaryFloat.TryRound(inline, scaleExponent, single, out var fast)
            ? fast
            : BoundedBinaryFloat.Round(inline, scaleExponent, single);
    }

    // Kept out of line so that the common short forms do not pay for the stack buffer.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static double MagnitudeOfLongForm(
        ReadOnlySpan<char> mantissa,
        in FloatDigitScan scan,
        int exponent,
        bool single
    )
    {
        Span<byte> digits = stackalloc byte[FloatDigitScanner.MaxCollected];
        var count = FloatDigitScanner.Collect(mantissa, scan, digits, out var digitsExponent);
        return BoundedBinaryFloat.Round(digits.Slice(0, count), exponent + digitsExponent, single);
    }

    private static DatatypeError ParseExponent(ReadOnlySpan<char> lexical, int start, out int exponent, out int offset)
    {
        exponent = 0;
        offset = lexical.Length;
        var negative = start < lexical.Length && lexical[start] == '-';
        var i = start < lexical.Length && (negative || lexical[start] == '+') ? start + 1 : start;
        if (i == lexical.Length)
        {
            return DatatypeError.InvalidLexicalForm;
        }

        for (; i < lexical.Length; i++)
        {
            var c = lexical[i];
            if (c is < '0' or > '9')
            {
                offset = i;
                return DatatypeError.InvalidCharacter;
            }

            exponent = Math.Min((exponent * 10) + (c - '0'), ExponentCap);
        }

        exponent = negative ? -exponent : exponent;
        return DatatypeError.None;
    }

    private static string Format(double value, bool single)
    {
        if (double.IsNaN(value))
        {
            return "NaN";
        }

        var negative = BitConverter.DoubleToInt64Bits(value) < 0;
        if (double.IsInfinity(value))
        {
            return negative ? "-INF" : "INF";
        }

        var sign = negative ? "-" : string.Empty;
        if (value == 0)
        {
            return $"{sign}0.0E0";
        }

        var digits = BinaryFloat.ShortestDigits(Math.Abs(value), single, out var exponent);

        // At most 17 digits, sign, point, 'E' and a signed three-digit exponent.
        Span<char> text = stackalloc char[32];
        var length = 0;
        if (negative)
        {
            text[length++] = '-';
        }

        text[length++] = digits[0];
        text[length++] = '.';
        if (digits.Length > 1)
        {
            digits.AsSpan(1).CopyTo(text.Slice(length));
            length += digits.Length - 1;
        }
        else
        {
            text[length++] = '0';
        }

        text[length++] = 'E';
        if (exponent < 0)
        {
            text[length++] = '-';
            exponent = -exponent;
        }

        var exponentDigits =
            exponent >= 100 ? 3
            : exponent >= 10 ? 2
            : 1;
        for (var i = exponentDigits - 1; i >= 0; i--, exponent /= 10)
        {
            text[length + i] = (char)('0' + (exponent % 10));
        }

        return text.Slice(0, length + exponentDigits).ToString();
    }
}
