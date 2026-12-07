namespace NetEvolve.Schemas.Xml.Datatypes.Ordering;

using System;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Duration;

/// <summary>
/// The order of <see cref="XsdBigDateTime"/> values on the timeline: the rules of <see cref="DateTimeTimeline.Compare"/>, with the whole
/// 400-year cycles of a year beyond 17 digits added as seconds (the calendar repeats every 146097 days).
/// </summary>
internal static class BigDateTimeTimeline
{
    private const int MaxOffsetMinutes = 14 * 60;
    private const long SecondsPerCycle = 146097L * 86400L;

    /// <summary>Compares two values: equal timezone presence orders exactly, a missing timezone is bracketed by plus and minus 14 hours.</summary>
    internal static XsdOrder Compare(in XsdBigDateTime a, in XsdBigDateTime b)
    {
        if (a.Kind != b.Kind)
        {
            return XsdOrder.Incomparable;
        }

        var offsetA = a.TimezoneOffsetMinutes;
        var offsetB = b.TimezoneOffsetMinutes;
        if (offsetA.HasValue == offsetB.HasValue)
        {
            return Sign(TimeOnTimeline(in a, 0).CompareTo(TimeOnTimeline(in b, 0)));
        }

        // The value without timezone lies within 14 hours on either side of its reading as UTC.
        var zoneless = offsetA.HasValue ? b : a;
        var zoned = offsetA.HasValue ? a : b;
        var fixedTime = TimeOnTimeline(in zoned, 0);
        XsdOrder order;
        if (TimeOnTimeline(in zoneless, MaxOffsetMinutes).CompareTo(fixedTime) < 0)
        {
            order = XsdOrder.Less;
        }
        else if (TimeOnTimeline(in zoneless, -MaxOffsetMinutes).CompareTo(fixedTime) > 0)
        {
            order = XsdOrder.Greater;
        }
        else
        {
            return XsdOrder.Incomparable;
        }

        // The zoned value was compared as the right operand when it is the first one.
        return offsetA.HasValue ? Reverse(order) : order;
    }

    /// <summary>Maps a value to seconds on the timeline; <paramref name="extraMinutes"/> is added for the imputed timezone of a value without one.</summary>
    internal static XsdDecimal TimeOnTimeline(in XsdBigDateTime value, int extraMinutes)
    {
        var reduced = value.Reduced;
        var instant = DateTimeTimeline.TimeOnTimeline(in reduced, extraMinutes);
        var cycles = value.Cycles;
        return cycles.IsZero ? instant : instant.Add(new XsdDecimal(cycles * SecondsPerCycle, 0));
    }

    /// <summary>
    /// Adds a duration to a dateTime (XSD 1.1 Part 2, appendix E.3.3): the exact months first with the day pinned to the month, then the seconds.
    /// </summary>
    /// <remarks>
    /// The calendar repeats every 400 years, so the sum is computed on the year reduced into the cycle (400 to 799). The seconds of a duration
    /// have at most 17 digits of days, so they move the reduced year by fewer than 3 * 10^12 years, far inside a 64-bit year: the arithmetic
    /// of <see cref="DateTimeTimeline.Add"/> cannot overflow, and the whole cycles are restored from the exact year by
    /// <see cref="XsdBigDateTime.Normalize"/>.
    /// </remarks>
    internal static XsdBigDateTime Add(in XsdBigDuration duration, in XsdBigDateTime value)
    {
        var total = (value.Year * 12) + (value.Month - 1) + duration.Months;
        var year = BigInteger.DivRem(total, 12, out var monthIndex);
        if (monthIndex.Sign < 0)
        {
            monthIndex += 12;
            year -= 1;
        }

        var month = (int)monthIndex + 1;
        var reducedYear = 400 + XsdBigDateTime.ReduceToCycle(year);
        var source = value.Reduced;
        var pinned = XsdDateTime.Create(
            XsdDateTimeKind.DateTime,
            reducedYear,
            month,
            Math.Min(source.Day, XsdDateTime.DaysInMonth(reducedYear, month)),
            source.Hour,
            source.Minute,
            source.Second,
            source.TimezoneOffsetMinutes
        );
        var sum = DateTimeTimeline.Add(new XsdDuration(0, duration.Seconds), in pinned);
        return XsdBigDateTime.Normalize(sum, year + (sum.Year - reducedYear));
    }

    private static XsdOrder Sign(int comparison) =>
        comparison < 0 ? XsdOrder.Less
        : comparison > 0 ? XsdOrder.Greater
        : XsdOrder.Equal;

    private static XsdOrder Reverse(XsdOrder order) => order == XsdOrder.Less ? XsdOrder.Greater : XsdOrder.Less;
}
