namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Ordering;

using System.Globalization;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Ordering;

public class DateTimeTimelineMappingTests
{
    private static readonly string[] Seconds =
    [
        "00",
        "07",
        "30",
        "59",
        "01.5",
        "30.250",
        "59.123456789",
        "12.1234567890123456789",
        "00.0000000000000000001",
        "59.9999999999999999999",
    ];

    private static readonly string[] Zones = ["", "Z", "+14:00", "-14:00", "+05:30", "-00:30"];

    private static XsdDateTime Parse(string lexical, XsdDateTimeKind kind) =>
        XsdDateTime.Parse(lexical, kind, XsdVersion.V11).Value;

    private static async Task AssertSame(XsdDateTime value)
    {
        foreach (var extra in new[] { 0, -840, 840 })
        {
            var expected = DateTimeTimeline.TimeOnTimelineBig(in value, extra);
            var actual = DateTimeTimeline.TimeOnTimeline(in value, extra);
            await Assert.That(actual).IsEqualTo(expected);
            await Assert.That(actual.Scale).IsEqualTo(expected.Scale);
            await Assert.That(actual.GetHashCode()).IsEqualTo(expected.GetHashCode());
        }
    }

    [Test]
    public async Task TimeOnTimeline_DateTimes_MatchTheArbitraryPrecisionMapping()
    {
        foreach (var year in new[] { -9999, -401, -4, -1, 0, 1, 4, 100, 1900, 1972, 2000, 2024, 9999 })
        {
            var y = string.Format(CultureInfo.InvariantCulture, "{0}{1:0000}", year < 0 ? "-" : "", Math.Abs(year));
            foreach (var month in new[] { "01", "02", "12" })
            {
                foreach (var second in Seconds)
                {
                    foreach (var zone in Zones)
                    {
                        await AssertSame(Parse($"{y}-{month}-28T23:59:{second}{zone}", XsdDateTimeKind.DateTime));
                    }
                }
            }
        }
    }

    [Test]
    public async Task TimeOnTimeline_AllKinds_MatchTheArbitraryPrecisionMapping()
    {
        (string, XsdDateTimeKind)[] values =
        [
            ("2024-03-15Z", XsdDateTimeKind.Date),
            ("-0100-03-15+02:00", XsdDateTimeKind.Date),
            ("13:20:00.5-05:00", XsdDateTimeKind.Time),
            ("00:00:00", XsdDateTimeKind.Time),
            ("2024", XsdDateTimeKind.GYear),
            ("-0001Z", XsdDateTimeKind.GYear),
            ("2024-02", XsdDateTimeKind.GYearMonth),
            ("--02", XsdDateTimeKind.GMonth),
            ("--12-31Z", XsdDateTimeKind.GMonthDay),
            ("---15+01:00", XsdDateTimeKind.GDay),
        ];
        foreach (var (lexical, kind) in values)
        {
            await AssertSame(Parse(lexical, kind));
        }
    }

    [Test]
    [Arguments("99999999999-01-01T00:00:00Z")]
    [Arguments("-99999999999-01-01T00:00:00Z")]
    [Arguments("100000000000-06-01T00:00:00.5Z")]
    [Arguments("-100000000000-06-01T00:00:00.5Z")]
    [Arguments("99999999999999999-12-31T23:59:59.999Z")]
    [Arguments("-99999999999999999-01-01T00:00:00")]
    public async Task TimeOnTimeline_YearsAtAndBeyondTheInlineWindow_MatchTheArbitraryPrecisionMapping(
        string lexical
    ) => await AssertSame(Parse(lexical, XsdDateTimeKind.DateTime));

    [Test]
    public async Task Compare_OrdersDatesAndDateTimes()
    {
        var a = Parse("2024-03-15T10:20:30.5+01:00", XsdDateTimeKind.DateTime);
        var b = Parse("2024-03-15T12:20:30.5Z", XsdDateTimeKind.DateTime);
        var zoneless = Parse("2024-03-15T10:20:30", XsdDateTimeKind.DateTime);
        await Assert.That(DateTimeTimeline.Compare(in a, in b)).IsEqualTo(XsdOrder.Less);
        await Assert.That(DateTimeTimeline.Compare(in b, in a)).IsEqualTo(XsdOrder.Greater);
        await Assert.That(DateTimeTimeline.Compare(in a, in a)).IsEqualTo(XsdOrder.Equal);
        await Assert.That(DateTimeTimeline.Compare(in a, in zoneless)).IsEqualTo(XsdOrder.Incomparable);
    }
}
