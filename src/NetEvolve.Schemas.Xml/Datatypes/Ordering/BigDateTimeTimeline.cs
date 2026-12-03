namespace NetEvolve.Schemas.Xml.Datatypes.Ordering;

using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;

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

    private static XsdOrder Sign(int comparison) =>
        comparison < 0 ? XsdOrder.Less
        : comparison > 0 ? XsdOrder.Greater
        : XsdOrder.Equal;

    private static XsdOrder Reverse(XsdOrder order) => order == XsdOrder.Less ? XsdOrder.Greater : XsdOrder.Less;
}
