namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Dates;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>
/// The <c>$place</c> argument of the date formatting (#2219): an IANA time zone name resolved by the platform adjusts the value
/// to the offset of that zone, and <c>N</c> writes the name of the zone. The tests are hard on every target framework that
/// resolves IANA ids.
/// </summary>
public class FormatDateTimeZoneTests
{
    private const string Offset = "[H01]:[m01] [Z]";
    private const string Name = "[H01]:[m01] [ZN]";

    [Test]
    [Arguments("2015-02-15T12:00:00Z", Offset, "America/New_York", "07:00 -05:00")]
    [Arguments("2015-08-15T12:00:00Z", Offset, "America/New_York", "08:00 -04:00")]
    [Arguments("2015-02-15T12:00:00Z", Offset, "Europe/Paris", "13:00 +01:00")]
    [Arguments("2015-08-15T12:00:00Z", Offset, "Europe/Paris", "14:00 +02:00")]
    [Arguments("2015-02-15T12:00:00Z", Name, "America/New_York", "07:00 EST")]
    [Arguments("2015-08-15T12:00:00Z", Name, "America/New_York", "08:00 EDT")]
    [Arguments("2015-02-15T12:00:00Z", Name, "Europe/Paris", "13:00 CET")]
    [Arguments("2015-08-15T12:00:00Z", Name, "Europe/Paris", "14:00 CEST")]
    [Arguments("2015-02-15T12:00:00Z", "[Zn]", "America/New_York", "est")]
    [Arguments("2015-02-15T23:30:00-03:00", "[D] [H01]:[m01] [Z]", "Europe/Paris", "16 03:30 +01:00")]
    public async Task Place_AdjustsTheDateTime(string value, string picture, string place, string expected) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-dateTime", value, picture, "en", null, place))
            .IsEqualTo(expected);

    [Test]
    [Arguments("Mars/Olympus_Mons")]
    [Arguments("")]
    [Arguments(null)]
    [Arguments("..")]
    public async Task Place_Unknown_KeepsTheValue(string? place) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-dateTime", "2015-08-15T12:00:00Z", Name, "en", null, place))
            .IsEqualTo("12:00 GMT");

    [Test]
    public async Task Place_WithoutTimezoneInTheValue_KeepsTheValue() =>
        await Assert
            .That(
                FormatDateTimeHarness.Format(
                    "format-dateTime",
                    "2015-08-15T12:00:00",
                    Offset,
                    "en",
                    null,
                    "America/New_York"
                )
            )
            .IsEqualTo("12:00 ");

    [Test]
    public async Task Place_Date_KeepsTheValue() =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", "2015-08-15Z", "[D] [Z]", "en", null, "Europe/Paris"))
            .IsEqualTo("15 +00:00");

    [Test]
    [Arguments("12:00:00-10:00", Name, "America/New_York", "17:00 EST")]
    [Arguments("12:00:00-05:00", Name, "America/New_York", "12:00 EST")]
    [Arguments("12:00:00Z", Name, "America/New_York", "07:00 EST")]
    [Arguments("12:00:00+05:30", Name, "America/New_York", "01:30 EST")]
    [Arguments("12:00:00+13:00", Name, "America/New_York", "18:00 EST")]
    [Arguments("12:00:00Z", Offset, "Europe/Paris", "13:00 +01:00")]
    [Arguments("12:00:00Z", Name, "Europe/Paris", "13:00 CET")]
    public async Task Place_AdjustsTheTimeToTheStandardOffsetOfTheZone(
        string value,
        string picture,
        string place,
        string expected
    ) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-time", value, picture, "en", null, place))
            .IsEqualTo(expected);

    [Test]
    public async Task Place_WithATime_WithoutTimezone_KeepsTheValue() =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-time", "12:00:00", Offset, "en", null, "Europe/Paris"))
            .IsEqualTo("12:00 ");

    [Test]
    [Arguments("2018-01-01T12:00:00-10:00", "12:00 HST")]
    [Arguments("2018-01-01T12:00:00-05:00", "12:00 EST")]
    [Arguments("2018-01-01T12:00:00Z", "12:00 GMT")]
    [Arguments("2018-01-01T12:00:00+05:30", "12:00 IST")]
    [Arguments("2018-01-01T12:00:00+13:00", "12:00 +13:00")]
    [Arguments("2018-07-01T12:00:00-10:00", "12:00 HST")]
    [Arguments("2018-07-01T12:00:00-05:00", "12:00 CDT")]
    [Arguments("2018-07-01T12:00:00-04:00", "12:00 EDT")]
    [Arguments("2018-07-01T12:00:00-07:00", "12:00 PDT")]
    [Arguments("2018-01-01T12:00:00-07:00", "12:00 MST")]
    [Arguments("2018-01-01T12:00:00-09:00", "12:00 AKST")]
    [Arguments("2018-07-01T12:00:00Z", "12:00 GMT")]
    [Arguments("2018-07-01T12:00:00+05:30", "12:00 IST")]
    [Arguments("2018-07-01T12:00:00+13:00", "12:00 +13:00")]
    public async Task CountryPlace_NamesTheOffsetOfTheValue_InXPath31(string value, string expected)
    {
        await Assert
            .That(FormatDateTimeHarness.Format("format-dateTime", value, Name, "en", null, "us"))
            .IsEqualTo(expected);
        await Assert
            .That(FormatDateTimeHarness.Format("format-dateTime", value, Name, "en", null, "US"))
            .IsEqualTo(expected);
    }

    [Test]
    [Arguments("2018-01-01T12:00:00-05:00", "12:00 EST")]
    [Arguments("2018-07-01T12:00:00-05:00", "12:00 CDT")]
    [Arguments("2018-01-01T12:00:00+05:30", "12:00 IST")]
    [Arguments("2018-01-01T12:00:00+13:00", "12:00 +13:00")]
    public async Task CountryPlace_NamesTheOffsetOfTheValue_InXPath40(string value, string expected) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-dateTime", value, Name, "us", XPathVersion.V40))
            .IsEqualTo(expected);

    [Test]
    [Arguments("12:00:00-10:00", "12:00 HST")]
    [Arguments("12:00:00-05:00", "12:00 EST")]
    [Arguments("12:00:00Z", "12:00 GMT")]
    [Arguments("12:00:00+05:30", "12:00 IST")]
    [Arguments("12:00:00+13:00", "12:00 +13:00")]
    public async Task CountryPlace_NamesTheOffsetOfATime_WithoutMovingIt(string value, string expected) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-time", value, Name, "en", null, "us"))
            .IsEqualTo(expected);

    [Test]
    public async Task CountryPlace_KeepsTheValue_AndTheOffsetFormsOfTheOtherPresentations()
    {
        await Assert
            .That(
                FormatDateTimeHarness.Format(
                    "format-dateTime",
                    "2018-01-01T12:00:00-10:00",
                    "[H01]:[m01] [Z] [z]",
                    "en",
                    null,
                    "us"
                )
            )
            .IsEqualTo("12:00 -10:00 GMT-10:00");
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", "2018-01-01-05:00", "[D] [ZN]", "en", null, "us"))
            .IsEqualTo("1 GMT-05:00");
    }

    [Test]
    [Arguments("zz")]
    [Arguments("usa")]
    [Arguments("u")]
    public async Task CountryPlace_Unknown_KeepsTheBehaviorWithoutAPlace(string place) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-dateTime", "2018-01-01T12:00:00+13:00", Name, "en", null, place))
            .IsEqualTo("12:00 GMT+13:00");

    [Test]
    public async Task WithoutAPlace_AnUnknownNameStaysTheOffsetWithGmt() =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-dateTime", "2018-01-01T12:00:00+13:00", Name))
            .IsEqualTo("12:00 GMT+13:00");

    [Test]
    public async Task Place_BeyondTheRangeOfTheZoneData_KeepsTheValue() =>
        await Assert
            .That(
                FormatDateTimeHarness.Format(
                    "format-dateTime",
                    "-20000-01-01T00:00:00Z",
                    Offset,
                    "en",
                    null,
                    "Europe/Paris"
                )
            )
            .IsEqualTo("00:00 +00:00");

    [Test]
    [Arguments("Eastern Standard Time", "Eastern Daylight Time", false, "EST")]
    [Arguments("Eastern Standard Time", "Eastern Daylight Time", true, "EDT")]
    [Arguments("Central European Standard Time", "Central European Summer Time", false, "CET")]
    [Arguments("Central European Standard Time", "Central European Summer Time", true, "CEST")]
    [Arguments("Romance Standard Time", "Romance Daylight Time", false, "CET")]
    [Arguments("Romance Standard Time", "Romance Daylight Time", true, "CEST")]
    [Arguments("Greenwich Mean Time", "Greenwich Summer Time", false, "GMT")]
    [Arguments("CET", "CEST", true, "CEST")]
    [Arguments("Ab Cd", "Ab Cd", false, "AC")]
    [Arguments("UTC+05:30", "UTC+05:30", false, null)]
    [Arguments("India", "India", false, null)]
    [Arguments("X", "X", false, null)]
    [Arguments("Far Away Standard Time Zone Name", "Far Away Standard Time Zone Name", false, null)]
    public async Task Abbreviate_ReducesTheEnglishNames(
        string standard,
        string daylight,
        bool daylightSaving,
        string? expected
    ) => await Assert.That(DatePlace.Abbreviate(standard, daylight, daylightSaving)).IsEqualTo(expected);

    [Test]
    public async Task Place_WithoutAbbreviation_FallsBackToTheOffset() =>
        await Assert
            .That(
                FormatDateTimeHarness.Format("format-dateTime", "2015-08-15T12:00:00+05:30", Name, "en", null, "Mars/X")
            )
            .IsEqualTo("12:00 GMT+05:30");
}
