namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Dates;

using System.Threading.Tasks;

/// <summary>
/// The calendars of the date formatting (#84): Old Style (Julian, <c>OS</c>), Buddhist Era (<c>BE</c>), and Anno Hegirae (<c>AH</c>,
/// the tabular civil calendar), and the fallback for every other calendar of the specification.
/// </summary>
public class FormatDateTimeCalendarTests
{
    private const string Picture = "[Y0001]-[M01]-[D01] [EN] [CN]";

    [Test]
    [Arguments("2003-09-07", "OS", "2003-08-25 AD OS")]
    [Arguments("2000-01-01", "OS", "1999-12-19 AD OS")]
    [Arguments("1582-10-15", "OS", "1582-10-05 AD OS")]
    [Arguments("1900-03-01", "OS", "1900-02-17 AD OS")]
    [Arguments("2100-03-01", "OS", "2100-02-16 AD OS")]
    [Arguments("2024-03-11", "OS", "2024-02-27 AD OS")]
    [Arguments("2024-02-29", "OS", "2024-02-16 AD OS")]
    [Arguments("1970-01-01", "OS", "1969-12-19 AD OS")]
    [Arguments("0200-03-01", "OS", "0200-03-01 AD OS")]
    [Arguments("0001-01-01", "OS", "0001-01-03 AD OS")]
    [Arguments("2003-09-07", "BE", "2546-09-07 BE BE")]
    [Arguments("0001-01-01", "BE", "0544-01-01 BE BE")]
    [Arguments("-0543-05-05", "BE", "0000-05-05 BBE BE")]
    [Arguments("-0600-05-05", "BE", "0057-05-05 BBE BE")]
    [Arguments("2003-09-07", "AH", "1424-07-10 AH AH")]
    [Arguments("2000-01-01", "AH", "1420-09-24 AH AH")]
    [Arguments("2024-03-11", "AH", "1445-09-01 AH AH")]
    [Arguments("1970-01-01", "AH", "1389-10-22 AH AH")]
    [Arguments("2100-03-01", "AH", "1523-12-19 AH AH")]
    [Arguments("0622-07-19", "AH", "0001-01-01 AH AH")]
    [Arguments("0622-07-18", "AH", "0000-12-29 BH AH")]
    public async Task Date_IsConvertedToTheCalendar(string value, string calendar, string expected) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", value, Picture, "en", calendar))
            .IsEqualTo(expected);

    [Test]
    [Arguments("2003-09-07", "OS", "August")]
    [Arguments("2003-09-07", "BE", "September")]
    [Arguments("2000-01-01", "AH", "Ramadan")]
    [Arguments("0622-07-19", "AH", "Muharram")]
    [Arguments("1970-01-01", "AH", "Shawwal")]
    [Arguments("2100-03-01", "AH", "Dhu al-Hijjah")]
    public async Task MonthName_FollowsTheCalendar(string value, string calendar, string expected) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", value, "[MNn]", "en", calendar))
            .IsEqualTo(expected);

    [Test]
    public async Task MonthName_OfTheJulianCalendar_UsesTheLanguageTable() =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", "2003-09-07", "[MNn]", "de", "OS"))
            .IsEqualTo("August");

    [Test]
    [Arguments("[MNn,*-3]", "Ram")]
    [Arguments("[MN,*-3]", "RAM")]
    [Arguments("[Mn]", "ramadan")]
    public async Task MonthName_OfTheIslamicCalendar_HonorsWidthAndCase(string picture, string expected) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", "2000-01-01", picture, "en", "AH"))
            .IsEqualTo(expected);

    [Test]
    [Arguments("2024-03-11", "OS", "[F1] [d] [W] [w]", "1 58 9 5")]
    [Arguments("2024-03-11", "AH", "[FNn] [d] [W]", "Monday 237 35")]
    [Arguments("2024-03-11", "BE", "[d] [W] [w]", "71 11 2")]
    [Arguments("2024-03-11", null, "[d] [W] [w]", "71 11 2")]
    public async Task DayOfYearAndWeeks_FollowTheCalendar(
        string value,
        string? calendar,
        string picture,
        string expected
    ) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", value, picture, "en", calendar))
            .IsEqualTo(expected);

    [Test]
    [Arguments("OS")]
    [Arguments("BE")]
    [Arguments("AH")]
    public async Task DateTime_KeepsTheTimeComponents(string calendar) =>
        await Assert
            .That(
                FormatDateTimeHarness.Format(
                    "format-dateTime",
                    "2003-09-07T09:15:06.456",
                    "[H01]:[m01]:[s01].[f001]",
                    "en",
                    calendar
                )
            )
            .IsEqualTo("09:15:06.456");

    [Test]
    [Arguments("OS")]
    [Arguments("BE")]
    [Arguments("AH")]
    public async Task Time_WithACalendar_HasNoDateFallback(string calendar) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-time", "09:15:06", "[H01]:[m01]", "en", calendar))
            .IsEqualTo("09:15");

    [Test]
    [Arguments("AM")]
    [Arguments("AP")]
    [Arguments("AS")]
    [Arguments("CB")]
    [Arguments("CL")]
    [Arguments("CS")]
    [Arguments("EE")]
    [Arguments("JE")]
    [Arguments("SH")]
    [Arguments("ZR")]
    public async Task OtherCalendarsOfTheSpecification_FallBackToGregorian(string calendar) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", "2003-09-07", Picture, "en", calendar))
            .IsEqualTo("[Calendar: AD]2003-09-07 AD AD");

    [Test]
    [Arguments("OS", "10000000000000-05-05")]
    [Arguments("BE", "-10000000000000-05-05")]
    [Arguments("AH", "10000000000000-05-05")]
    public async Task YearBeyondTheRangeOfTheCalendar_FallsBackToGregorian(string calendar, string value) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", value, "[Y]-[M01]", "en", calendar))
            .IsEqualTo("[Calendar: AD]10000000000000-05");

    [Test]
    [Arguments("Q{}OS", "2003-08-25")]
    [Arguments("Q{}BE", "2546-09-07")]
    public async Task CalendarName_InNoNamespace_SelectsTheCalendar(string calendar, string expected) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", "2003-09-07", "[Y]-[M01]-[D01]", "en", calendar))
            .IsEqualTo(expected);

    [Test]
    public async Task CalendarName_InANamespace_FallsBack() =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", "2003-09-07", "[Y]", "en", "Q{http://example.com/}OS"))
            .IsEqualTo("[Calendar: AD]2003");
}
