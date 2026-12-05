namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Dates;

using System.Threading.Tasks;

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
    public async Task Place_DateAndTime_KeepTheValue()
    {
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", "2015-08-15Z", "[D] [Z]", "en", null, "Europe/Paris"))
            .IsEqualTo("15 +00:00");
        await Assert
            .That(FormatDateTimeHarness.Format("format-time", "12:00:00Z", Offset, "en", null, "Europe/Paris"))
            .IsEqualTo("12:00 +00:00");
    }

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
}
