namespace NetEvolve.Schemas.Xml.Datatypes.DateTime;

using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Ordering;

/// <summary>
/// A value of the date and time datatypes whose year may have more than 17 digits: the opt-in counterpart of <see cref="XsdDateTime"/>,
/// which keeps its cap (DT0011) and its layout. The lexical rules, the canonical form, and the value rules are those of
/// <see cref="XsdDateTime"/>; only the year is an exact <see cref="BigInteger"/>.
/// </summary>
/// <remarks>
/// <para>
/// Limitations: the lexical form, the equality, the order on the timeline, and the addition of an
/// <see cref="Duration.XsdBigDuration"/> are defined (#409, #2400); XPath uses it when its static context opts in; the facets validate it through <see cref="Duration.BigTemporalDatatypes"/> (#2434). A fraction is still capped by the digit cap of
/// <see cref="XsdDecimal"/> (DT0010), and it wins over a year beyond 17 digits.
/// </para>
/// <para>
/// Representation: a value with a year of at most 17 digits holds an <see cref="XsdDateTime"/>. A longer year is held as the exact year
/// plus an <see cref="XsdDateTime"/> whose year is the one between 400 and 799 with the same remainder modulo 400; the calendar repeats
/// every 400 years, so the leap-day rule and the day of the week follow from it, and the timeline adds the whole cycles.
/// </para>
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly struct XsdBigDateTime : IEquatable<XsdBigDateTime>
{
    private const long MaxInlineYear = 99_999_999_999_999_999;
    private const int CycleYears = 400;

    private readonly XsdDateTime _value;

    private XsdBigDateTime(XsdDateTime value, BigInteger year)
    {
        _value = value;
        Year = year;
    }

    /// <summary>Gets the type the value belongs to.</summary>
    public XsdDateTimeKind Kind => _value.Kind;

    /// <summary>Gets the exact year; negative before the common era, and zero for a type without a year.</summary>
    public BigInteger Year { get; }

    /// <summary>Gets the month, 1 to 12; zero for a <c>time</c>.</summary>
    public int Month => _value.Month;

    /// <summary>Gets the day, 1 to 31; zero for a <c>time</c>, <c>gYear</c>, <c>gYearMonth</c>, and <c>gMonth</c>.</summary>
    public int Day => _value.Day;

    /// <summary>Gets the hour, 0 to 23.</summary>
    public int Hour => _value.Hour;

    /// <summary>Gets the minute, 0 to 59.</summary>
    public int Minute => _value.Minute;

    /// <summary>Gets the second including the fraction, 0 up to but excluding 60.</summary>
    public XsdDecimal Second => _value.Second;

    /// <summary>Gets the timezone offset in minutes, or <see langword="null"/> when the value has no timezone.</summary>
    public int? TimezoneOffsetMinutes => _value.TimezoneOffsetMinutes;

    /// <summary>Gets the value with the year reduced into the cycle, which is the value itself for a year of at most 17 digits.</summary>
    internal XsdDateTime Reduced => _value;

    /// <summary>Gets the whole 400-year cycles between <see cref="Year"/> and the year of <see cref="Reduced"/>; zero for a year of at most 17 digits.</summary>
    internal BigInteger Cycles => (Year - _value.Year) / CycleYears;

    /// <summary>
    /// Parses a lexical form like <see cref="XsdDateTime.Parse"/>, but keeps a year with more than 17 digits exactly instead of reporting
    /// <see cref="DatatypeError.YearOrComponentCap"/>.
    /// </summary>
    /// <param name="lexical">The lexical form, already whitespace-collapsed.</param>
    /// <param name="kind">The type whose lexical space applies.</param>
    /// <param name="version">The XSD version; year 0 exists only in <see cref="XsdVersion.V11"/>.</param>
    /// <returns>The value, or the error with the offset.</returns>
    public static ParseResult<XsdBigDateTime> Parse(
        ReadOnlySpan<char> lexical,
        XsdDateTimeKind kind,
        XsdVersion version
    )
    {
        var plain = XsdDateTime.Parse(lexical, kind, version);
        if (plain.Success)
        {
            return new(Normalize(plain.Value, plain.Value.Year));
        }

        if (plain.Error != DatatypeError.YearOrComponentCap || !HasYear(kind))
        {
            return new(plain.Error, plain.ErrorOffset);
        }

        // The year has more than 17 digits and the rest of the form is valid: parse the same form with the year reduced into the cycle,
        // which decides the leap day, the rollover of 24:00:00, and the fraction cap exactly as for the exact year.
        var negative = lexical[0] == '-';
        var start = negative ? 1 : 0;
        var end = start;
        while (end < lexical.Length && lexical[end] is >= '0' and <= '9')
        {
            end++;
        }

        var magnitude = BigInteger.Parse(lexical.Slice(start, end - start).ToString(), CultureInfo.InvariantCulture);
        var exact = negative ? -magnitude : magnitude;
        var reduced = CycleYears + ReduceToCycle(exact);
        var form = string.Concat(reduced.ToString("D4", CultureInfo.InvariantCulture), lexical.Slice(end).ToString());
        var parsed = XsdDateTime.Parse(form.AsSpan(), kind, version);
        if (!parsed.Success)
        {
            return new(parsed.Error, parsed.ErrorOffset + end - 4);
        }

        // Only the rollover of 24:00:00 on December 31 moves the year, by one.
        return new(Normalize(parsed.Value, exact + (parsed.Value.Year - reduced)));
    }

    /// <summary>
    /// Compares two values on the timeline (XSD 1.1 Part 2, section 3.3.7.4): a value without timezone is incomparable to a zoned value
    /// within 14 hours, and so are values of different kinds.
    /// </summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns>The order of <paramref name="left"/> relative to <paramref name="right"/>.</returns>
    public static XsdOrder Compare(in XsdBigDateTime left, in XsdBigDateTime right) =>
        BigDateTimeTimeline.Compare(in left, in right);

    /// <summary>Adds a duration to a <c>dateTime</c> (XSD 1.1 Part 2, appendix E.3.3): the months first with the day pinned to the month, then the seconds.</summary>
    /// <param name="duration">The duration to add.</param>
    /// <returns>The sum, with the timezone of this value.</returns>
    /// <exception cref="InvalidOperationException">The value is not a <c>dateTime</c>.</exception>
    public XsdBigDateTime Add(in Duration.XsdBigDuration duration) =>
        Kind == XsdDateTimeKind.DateTime
            ? BigDateTimeTimeline.Add(in duration, in this)
            : throw new InvalidOperationException($"A duration is added to a dateTime, not to a {Kind}.");

    /// <summary>Gets the canonical lexical form: the year with at least four digits, the shortest fraction, and <c>Z</c> for a zero offset.</summary>
    /// <returns>The canonical form.</returns>
    public override string ToString()
    {
        var text = _value.ToString();
        if (!HasYear(Kind) || Year == _value.Year)
        {
            return text;
        }

        var start = text[0] == '-' ? 1 : 0;
        var end = start;
        while (end < text.Length && text[end] is >= '0' and <= '9')
        {
            end++;
        }

        var digits = BigInteger.Abs(Year).ToString(CultureInfo.InvariantCulture);
        return string.Concat(Year.Sign < 0 ? "-" : string.Empty, digits, text.Substring(end));
    }

    /// <inheritdoc />
    public bool Equals(XsdBigDateTime other) => Year == other.Year && _value.Equals(other._value);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XsdBigDateTime other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => unchecked((_value.GetHashCode() * 397) ^ Year.GetHashCode());

    /// <summary>Determines whether two values are equal.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when equal.</returns>
    public static bool operator ==(XsdBigDateTime left, XsdBigDateTime right) => left.Equals(right);

    /// <summary>Determines whether two values differ.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when different.</returns>
    public static bool operator !=(XsdBigDateTime left, XsdBigDateTime right) => !left.Equals(right);

    private static bool HasYear(XsdDateTimeKind kind) =>
        kind is XsdDateTimeKind.DateTime or XsdDateTimeKind.Date or XsdDateTimeKind.GYear or XsdDateTimeKind.GYearMonth;

    internal static int ReduceToCycle(BigInteger year) => (int)(((year % CycleYears) + CycleYears) % CycleYears);

    // Equal years get equal representations: the inline year within 17 digits, the year of the cycle (400 to 799) beyond.
    internal static XsdBigDateTime Normalize(XsdDateTime value, BigInteger year)
    {
        if (!HasYear(value.Kind))
        {
            return new(value, BigInteger.Zero);
        }

        var inline = BigInteger.Abs(year) <= MaxInlineYear ? (long)year : CycleYears + ReduceToCycle(year);
        if (inline == value.Year)
        {
            return new(value, year);
        }

        return new(
            XsdDateTime.Create(
                value.Kind,
                inline,
                value.Month,
                value.Day,
                value.Hour,
                value.Minute,
                value.Second,
                value.TimezoneOffsetMinutes
            ),
            year
        );
    }
}
