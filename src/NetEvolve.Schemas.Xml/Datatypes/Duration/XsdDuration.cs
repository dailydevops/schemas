namespace NetEvolve.Schemas.Xml.Datatypes.Duration;

using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;

/// <summary>
/// The value of <c>duration</c>, <c>yearMonthDuration</c>, and <c>dayTimeDuration</c> (XSD 1.1 Part 2, section 3.3.6): a month
/// count and an exact decimal second count that always share one sign.
/// </summary>
/// <remarks>
/// Limitation: each integer component of a lexical form is capped at 17 digits (<see cref="DatatypeError.YearOrComponentCap"/>),
/// so the month count fits a <see cref="long"/>; <see cref="XsdBigDuration"/> keeps longer year and month counts exactly. The partial
/// order lives in the ordering namespace (DT-54).
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly struct XsdDuration : IEquatable<XsdDuration>
{
    private const int SecondsPerMinute = 60;
    private const int SecondsPerHour = 3600;
    private const int SecondsPerDay = 86400;

    // ulong.MaxValue / 10^scale - 1 for each scale the inline mapping accepts (0 to 18).
    private static readonly ulong[] MaxSafeWhole = CreateMaxSafeWhole();

    internal XsdDuration(long months, XsdDecimal seconds)
    {
        Months = months;
        Seconds = seconds;
    }

    private static ulong[] CreateMaxSafeWhole()
    {
        var limits = new ulong[19];
        for (var scale = 0; scale < limits.Length; scale++)
        {
            limits[scale] = (ulong.MaxValue / XsdDecimal.Pow10[scale]) - 1;
        }

        return limits;
    }

    /// <summary>Gets the signed number of months: twelve per year.</summary>
    public long Months { get; }

    /// <summary>Gets the signed number of seconds: 86400 per day, 3600 per hour, 60 per minute, plus the fraction.</summary>
    public XsdDecimal Seconds { get; }

    /// <summary>Parses a duration without whitespace handling.</summary>
    /// <param name="lexical">The lexical form.</param>
    /// <param name="kind">The lexical space to accept.</param>
    /// <returns>The value, or the error with its offset.</returns>
    public static ParseResult<XsdDuration> Parse(ReadOnlySpan<char> lexical, DurationKind kind = DurationKind.Duration)
    {
        var error = DurationLexical.Scan(lexical, kind, out var parts, out var offset);
        return error == DatatypeError.None
            ? new ParseResult<XsdDuration>(Map(lexical, ref parts))
            : new ParseResult<XsdDuration>(error, offset);
    }

    /// <summary>Maps a form that passed the lexical scan.</summary>
    internal static XsdDuration Map(ReadOnlySpan<char> lexical, ref DurationLexical.Parts p)
    {
        var months = (p.Years * 12) + p.Months;
        if (TryMapInline(ref p, out var inline))
        {
            return new XsdDuration(p.Negative ? -months : months, inline);
        }

        var mantissa =
            (new BigInteger(p.Days) * SecondsPerDay)
            + (new BigInteger(p.Hours) * SecondsPerHour)
            + (new BigInteger(p.Minutes) * SecondsPerMinute)
            + p.Seconds;
        var scale = p.FractionLength;
        if (scale > 0)
        {
            mantissa = (mantissa * BigInteger.Pow(10, scale)) + Fraction(lexical.Slice(p.FractionStart, scale));
        }

        return p.Negative
            ? new XsdDuration(-months, new XsdDecimal(-mantissa, scale))
            : new XsdDuration(months, new XsdDecimal(mantissa, scale));
    }

    // The common case: the second count and its fraction fit 64 bits, so no BigInteger is built.
    private static bool TryMapInline(ref DurationLexical.Parts p, out XsdDecimal seconds)
    {
        seconds = default;
        const long Limit = 1_000_000_000_000;
        var scale = p.FractionLength;
        if (p.Days > Limit || p.Hours > Limit || p.Minutes > Limit || p.Seconds > Limit || scale > 18)
        {
            return false;
        }

        var whole = (ulong)(
            (p.Days * SecondsPerDay) + (p.Hours * SecondsPerHour) + (p.Minutes * SecondsPerMinute) + p.Seconds
        );
        var fraction = p.FractionValue;
        var factor = XsdDecimal.Pow10[scale];

        // fraction < factor, so a whole count up to the per-scale limit cannot overflow; only the rest needs the exact check.
        if (whole > MaxSafeWhole[scale] && whole > (ulong.MaxValue - fraction) / factor)
        {
            return false;
        }

        seconds = XsdDecimal.FromInline(p.Negative, (whole * factor) + fraction, scale);
        return true;
    }

    /// <summary>Gets the canonical lexical form of the <c>duration</c> type.</summary>
    /// <returns>The canonical form.</returns>
    public override string ToString() => ToString(DurationKind.Duration);

    /// <summary>Gets the canonical lexical form; the kind only decides the spelling of zero.</summary>
    /// <param name="kind"><c>P0M</c> for <see cref="DurationKind.YearMonth"/>, <c>PT0S</c> otherwise.</param>
    /// <returns>The canonical form.</returns>
    public string ToString(DurationKind kind)
    {
        if (
            Seconds.TryGetInlineMagnitude(out var magnitude)
            && Seconds.Scale is >= 0 and <= 19
            && Months != long.MinValue
        )
        {
            Span<char> buffer = stackalloc char[128];
            var written = WriteInline(buffer, kind, magnitude);
            return buffer.Slice(0, written).ToString();
        }

        var builder = new StringBuilder();
        if (Months < 0 || Seconds.Sign < 0)
        {
            _ = builder.Append('-');
        }

        _ = builder.Append('P');
        var months = Math.Abs(Months);
        Append(builder, months / 12, 'Y');
        Append(builder, months % 12, 'M');

        var mantissa = BigInteger.Abs(Seconds.Mantissa);
        var scale = Seconds.Scale;
        var fraction = string.Empty;
        BigInteger whole;
        if (scale <= 0)
        {
            whole = mantissa * BigInteger.Pow(10, -scale);
        }
        else
        {
            whole = BigInteger.DivRem(mantissa, BigInteger.Pow(10, scale), out var remainder);
            fraction = remainder.ToString(CultureInfo.InvariantCulture).PadLeft(scale, '0');
        }

        var days = BigInteger.DivRem(whole, SecondsPerDay, out var rest);
        Append(builder, days, 'D');
        var daySeconds = (int)rest;
        if (daySeconds > 0 || fraction.Length > 0)
        {
            _ = builder.Append('T');
            Append(builder, daySeconds / SecondsPerHour, 'H');
            Append(builder, daySeconds % SecondsPerHour / SecondsPerMinute, 'M');
            var seconds = daySeconds % SecondsPerMinute;
            if (seconds > 0 || fraction.Length > 0)
            {
                _ = builder.Append(seconds.ToString(CultureInfo.InvariantCulture));
                if (fraction.Length > 0)
                {
                    _ = builder.Append('.').Append(fraction);
                }

                _ = builder.Append('S');
            }
        }

        if (builder[builder.Length - 1] == 'P')
        {
            _ = builder.Append(kind == DurationKind.YearMonth ? "0M" : "T0S");
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    public bool Equals(XsdDuration other) => Months == other.Months && Seconds.Equals(other.Seconds);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XsdDuration other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => unchecked((Months.GetHashCode() * 397) ^ Seconds.GetHashCode());

    /// <summary>Determines whether two durations are equal by value.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when equal.</returns>
    public static bool operator ==(XsdDuration left, XsdDuration right) => left.Equals(right);

    /// <summary>Determines whether two durations differ by value.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when not equal.</returns>
    public static bool operator !=(XsdDuration left, XsdDuration right) => !left.Equals(right);

    // The inline path: the seconds are a 64-bit magnitude with a scale of 0 to 19, so whole and fraction come from
    // ulong division. The longest form is below 100 characters.
    private int WriteInline(Span<char> buffer, DurationKind kind, ulong magnitude)
    {
        var position = 0;
        if (Months < 0 || Seconds.Sign < 0)
        {
            buffer[position++] = '-';
        }

        buffer[position++] = 'P';
        var months = (ulong)Math.Abs(Months);
        position = WriteComponent(buffer, position, months / 12, 'Y');
        position = WriteComponent(buffer, position, months % 12, 'M');

        var scale = Seconds.Scale;
        var factor = XsdDecimal.Pow10[scale];
        var whole = magnitude / factor;
        var fraction = magnitude % factor;
        position = WriteComponent(buffer, position, whole / SecondsPerDay, 'D');
        var daySeconds = (int)(whole % SecondsPerDay);
        if (daySeconds > 0 || scale > 0)
        {
            buffer[position++] = 'T';
            position = WriteComponent(buffer, position, (ulong)(daySeconds / SecondsPerHour), 'H');
            position = WriteComponent(buffer, position, (ulong)(daySeconds % SecondsPerHour / SecondsPerMinute), 'M');
            var seconds = daySeconds % SecondsPerMinute;
            if (seconds > 0 || scale > 0)
            {
                position = WriteNumber(buffer, position, (ulong)seconds, 1);
                if (scale > 0)
                {
                    buffer[position++] = '.';
                    position = WriteNumber(buffer, position, fraction, scale);
                }

                buffer[position++] = 'S';
            }
        }

        if (buffer[position - 1] == 'P')
        {
            var zero = kind == DurationKind.YearMonth ? "0M" : "T0S";
            zero.AsSpan().CopyTo(buffer.Slice(position));
            position += zero.Length;
        }

        return position;
    }

    private static int WriteComponent(Span<char> buffer, int position, ulong value, char designator)
    {
        if (value == 0)
        {
            return position;
        }

        position = WriteNumber(buffer, position, value, 1);
        buffer[position] = designator;
        return position + 1;
    }

    // The decimal digits of the value, padded with leading zeros to at least minDigits.
    private static int WriteNumber(Span<char> buffer, int position, ulong value, int minDigits)
    {
        var count = 1;
        for (var rest = value / 10; rest != 0; rest /= 10)
        {
            count++;
        }

        for (var pad = minDigits - count; pad > 0; pad--)
        {
            buffer[position++] = '0';
        }

        for (var i = position + count - 1; i >= position; i--)
        {
            buffer[i] = (char)('0' + (int)(value % 10));
            value /= 10;
        }

        return position + count;
    }

    private static void Append(StringBuilder builder, BigInteger value, char designator)
    {
        if (!value.IsZero)
        {
            _ = builder.Append(value.ToString(CultureInfo.InvariantCulture)).Append(designator);
        }
    }

    // The fraction digits in chunks of 18, so that every chunk fits an unsigned 64-bit integer.
    private static BigInteger Fraction(ReadOnlySpan<char> digits)
    {
        var result = BigInteger.Zero;
        for (var i = 0; i < digits.Length; i += 18)
        {
            var length = Math.Min(18, digits.Length - i);
            ulong chunk = 0;
            for (var j = 0; j < length; j++)
            {
                chunk = (chunk * 10) + (ulong)(digits[i + j] - '0');
            }

            result = (result * BigInteger.Pow(10, length)) + chunk;
        }

        return result;
    }
}
