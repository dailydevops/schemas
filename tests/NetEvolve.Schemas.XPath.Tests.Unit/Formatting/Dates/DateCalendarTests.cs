namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Dates;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>The calendar conversions of the date formatting (#84): round trips over a wide range, and a cross-check against the base class library.</summary>
public class DateCalendarTests
{
    public static IEnumerable<Func<string>> Designators() =>
        [() => "AD", () => "ISO", () => "OS", () => "BE", () => "AH"];

    private static DateCalendar Calendar(string designator) =>
        DateCalendars.TryResolve(designator, out var calendar)
            ? calendar!
            : throw new InvalidOperationException(designator);

    [Test]
    [MethodDataSource(nameof(Designators))]
    public async Task DayNumbers_RoundTripAndAreConsecutive(string designator)
    {
        var calendar = Calendar(designator);
        var previous = long.MinValue;
        var previousYear = 0L;
        var previousMonth = 0;
        var previousDay = 0;
        var failures = 0;
        for (var days = -1_500_000L; days <= 1_500_000L; days++)
        {
            calendar.FromDays(days, out var year, out var month, out var day);
            if (
                calendar.ToDays(year, month, day) != days
                || month < 1
                || month > calendar.MonthsInYear(year)
                || day < 1
                || day > calendar.DaysInMonth(year, month)
            )
            {
                failures++;
            }

            if (previous != long.MinValue)
            {
                var sameMonth = year == previousYear && month == previousMonth && day == previousDay + 1;
                var nextMonth =
                    day == 1
                    && previousDay == calendar.DaysInMonth(previousYear, previousMonth)
                    && (
                        (year == previousYear && month == previousMonth + 1)
                        || (
                            year == previousYear + 1
                            && month == 1
                            && previousMonth == calendar.MonthsInYear(previousYear)
                        )
                    );
                if (!sameMonth && !nextMonth)
                {
                    failures++;
                }
            }

            previous = days;
            previousYear = year;
            previousMonth = month;
            previousDay = day;
        }

        await Assert.That(failures).IsEqualTo(0);
    }

    [Test]
    public async Task Julian_MatchesTheBaseClassLibrary()
    {
        var julian = Calendar("OS");
        var bcl = new JulianCalendar();
        var failures = 0;
        for (var date = new DateTime(1, 3, 1); date < new DateTime(9999, 12, 1); date = date.AddDays(3))
        {
            var days = (long)(date - DateTime.UnixEpoch).TotalDays;
            julian.FromDays(days, out var year, out var month, out var day);
            if (year != bcl.GetYear(date) || month != bcl.GetMonth(date) || day != bcl.GetDayOfMonth(date))
            {
                failures++;
            }
        }

        await Assert.That(failures).IsEqualTo(0);
    }

    // The base class library numbers the days of the Hijri calendar from the Thursday epoch (one day later than the civil, Friday epoch).
    [Test]
    public async Task Islamic_MatchesTheBaseClassLibrary_OneDayEarlier()
    {
        var islamic = Calendar("AH");
        var bcl = new HijriCalendar();
        var failures = 0;
        for (var date = new DateTime(700, 1, 1); date < new DateTime(9000, 1, 1); date = date.AddDays(3))
        {
            var days = (long)(date - DateTime.UnixEpoch).TotalDays;
            islamic.FromDays(days, out var year, out var month, out var day);
            var shifted = date.AddDays(-1);
            if (year != bcl.GetYear(shifted) || month != bcl.GetMonth(shifted) || day != bcl.GetDayOfMonth(shifted))
            {
                failures++;
            }
        }

        await Assert.That(failures).IsEqualTo(0);
    }

    [Test]
    [Arguments("AD", true)]
    [Arguments("CE", true)]
    [Arguments("ISO", true)]
    [Arguments("OS", true)]
    [Arguments("BE", true)]
    [Arguments("AH", true)]
    [Arguments("SH", false)]
    [Arguments("JE", false)]
    [Arguments("ad", false)]
    public async Task TryResolve_KnowsTheDocumentedCalendars(string designator, bool known) =>
        await Assert.That(DateCalendars.TryResolve(designator, out _)).IsEqualTo(known);

    [Test]
    public async Task Calendars_AreTheDocumentedSet() =>
        await Assert.That(DateCalendars.Designators()).IsEquivalentTo(["AD", "CE", "ISO", "OS", "BE", "AH"]);

    [Test]
    [Arguments("AD", long.MaxValue, true)]
    [Arguments("OS", 1_000_000_000_000L, true)]
    [Arguments("OS", 1_000_000_000_001L, false)]
    [Arguments("BE", -1_000_000_000_001L, false)]
    [Arguments("AH", 1_000_000_000_000L, true)]
    public async Task Supports_BoundsTheYearOfTheConversions(string designator, long year, bool expected) =>
        await Assert.That(Calendar(designator).Supports(year)).IsEqualTo(expected);

    [Test]
    public async Task Julian_NamesBeforeTheEra_AreTheLanguageEras() =>
        await Assert.That(Calendar("OS").Era(-1, DateNamesRegistry.Default)).IsEqualTo("BC");
}
