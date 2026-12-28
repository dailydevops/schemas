namespace NetEvolve.Schemas.Xml.Datatypes.Duration;

using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Ordering;

/// <summary>
/// A value of the duration datatypes whose year and month counts may have more than 17 digits: the opt-in counterpart of
/// <see cref="XsdDuration"/>, which keeps its cap (<see cref="DatatypeError.YearOrComponentCap"/>) and its layout. The lexical
/// rules and the canonical form are those of <see cref="XsdDuration"/>; only the month count is an exact <see cref="BigInteger"/>.
/// </summary>
/// <remarks>
/// Limitations: the lexical form, the equality, the partial order, and the addition to <see cref="XsdBigDateTime"/> are defined
/// (#409, #2400); the facets validate it through <see cref="BigTemporalDatatypes"/> (#2434), and XPath uses it when its static context opts in. The day, hour, minute, and second components
/// keep their cap of 17 digits, and the second fraction keeps the digit cap of <see cref="XsdDecimal"/>. A form within the cap
/// is parsed by <see cref="XsdDuration"/> without any further allocation.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly struct XsdBigDuration : IEquatable<XsdBigDuration>
{
    private XsdBigDuration(BigInteger months, XsdDecimal seconds)
    {
        Months = months;
        Seconds = seconds;
    }

    // A value from its parts, which the caller keeps of one sign.
    internal static XsdBigDuration From(BigInteger months, XsdDecimal seconds) => new(months, seconds);

    /// <summary>Gets the exact signed number of months: twelve per year.</summary>
    public BigInteger Months { get; }

    /// <summary>Gets the signed number of seconds: 86400 per day, 3600 per hour, 60 per minute, plus the fraction.</summary>
    public XsdDecimal Seconds { get; }

    /// <summary>
    /// Parses a lexical form like <see cref="XsdDuration.Parse"/>, but keeps a year or month count with more than 17 digits exactly
    /// instead of reporting <see cref="DatatypeError.YearOrComponentCap"/>.
    /// </summary>
    /// <param name="lexical">The lexical form, already whitespace-collapsed.</param>
    /// <param name="kind">The lexical space to accept.</param>
    /// <returns>The value, or the error with its offset.</returns>
    public static ParseResult<XsdBigDuration> Parse(
        ReadOnlySpan<char> lexical,
        DurationKind kind = DurationKind.Duration
    )
    {
        var plain = XsdDuration.Parse(lexical, kind);
        if (plain.Success)
        {
            return new(new XsdBigDuration(plain.Value.Months, plain.Value.Seconds));
        }

        return plain.Error == DatatypeError.YearOrComponentCap
            ? ParseBeyondTheCap(lexical.ToString(), kind)
            : new(plain.Error, plain.ErrorOffset);
    }

    /// <summary>Compares two durations by the partial order of XSD 1.1 Part 2, section 3.3.6.2.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns>The order of <paramref name="left"/> relative to <paramref name="right"/>, possibly <see cref="XsdOrder.Incomparable"/>.</returns>
    public static XsdOrder Compare(in XsdBigDuration left, in XsdBigDuration right) =>
        DurationOrder.Compare(in left, in right);

    // Each year or month number beyond 17 digits is read exactly and replaced by a single zero, which the unchanged scanner then
    // accepts; the rest of the form is validated as for XsdDuration. Another component beyond the cap keeps its error.
    private static ParseResult<XsdBigDuration> ParseBeyondTheCap(string form, DurationKind kind)
    {
        var sign = form[0] == '-' ? -1 : 1;
        var big = BigInteger.Zero;
        var shift = 0;
        while (true)
        {
            var result = XsdDuration.Parse(form.AsSpan(), kind);
            if (result.Success)
            {
                return new(new XsdBigDuration(result.Value.Months + (sign * big), result.Value.Seconds));
            }

            var start = result.ErrorOffset;
            if (result.Error != DatatypeError.YearOrComponentCap)
            {
                return new(result.Error, start + shift);
            }

            var end = start;
            while (form[end] is >= '0' and <= '9')
            {
                end++;
            }

            var designator = form[end];
            var timeStart = form.AsSpan().IndexOf('T');
            var isYear = designator == 'Y';
            var isMonth = designator == 'M' && (timeStart < 0 || timeStart > start);
            if (!isYear && !isMonth)
            {
                return new(result.Error, start + shift);
            }

            var count = BigInteger.Parse(form.AsSpan(start, end - start).ToString(), CultureInfo.InvariantCulture);
            big += isYear ? count * 12 : count;
            form = string.Concat(form.Substring(0, start), "0", form.Substring(end));
            shift += end - start - 1;
        }
    }

    /// <summary>Gets the canonical lexical form of the <c>duration</c> type.</summary>
    /// <returns>The canonical form.</returns>
    public override string ToString() => ToString(DurationKind.Duration);

    /// <summary>Gets the canonical lexical form; the kind only decides the spelling of zero.</summary>
    /// <param name="kind"><c>P0M</c> for <see cref="DurationKind.YearMonth"/>, <c>PT0S</c> otherwise.</param>
    /// <returns>The canonical form.</returns>
    public string ToString(DurationKind kind)
    {
        var time = new XsdDuration(0, Seconds).ToString(kind);
        if (Months.IsZero)
        {
            return time;
        }

        // The seconds share the sign of the months: the form after "P" is the day and time part, or empty for zero seconds.
        var tail = Seconds.Sign == 0 ? string.Empty : time.Substring(time.AsSpan().IndexOf('P') + 1);
        var years = BigInteger.DivRem(BigInteger.Abs(Months), 12, out var months);
        var builder = new StringBuilder();
        _ = builder.Append(Months.Sign < 0 ? "-P" : "P");
        if (!years.IsZero)
        {
            _ = builder.Append(years.ToString(CultureInfo.InvariantCulture)).Append('Y');
        }

        if (!months.IsZero)
        {
            _ = builder.Append(months.ToString(CultureInfo.InvariantCulture)).Append('M');
        }

        return builder.Append(tail).ToString();
    }

    /// <inheritdoc />
    public bool Equals(XsdBigDuration other) => Months == other.Months && Seconds.Equals(other.Seconds);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XsdBigDuration other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => unchecked((Months.GetHashCode() * 397) ^ Seconds.GetHashCode());

    /// <summary>Determines whether two durations are equal by value.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when equal.</returns>
    public static bool operator ==(XsdBigDuration left, XsdBigDuration right) => left.Equals(right);

    /// <summary>Determines whether two durations differ by value.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when not equal.</returns>
    public static bool operator !=(XsdBigDuration left, XsdBigDuration right) => !left.Equals(right);
}
