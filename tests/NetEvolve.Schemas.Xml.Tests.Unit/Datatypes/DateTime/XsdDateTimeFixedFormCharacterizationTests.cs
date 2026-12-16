namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.DateTime;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;

public class XsdDateTimeFixedFormCharacterizationTests
{
    [Test]
    [Arguments("2024-01-01T00:00:00", 2024L, 1, 1, 0, 0, "0", null)]
    [Arguments("2024-05-17T13:45:30Z", 2024L, 5, 17, 13, 45, "30", 0)]
    [Arguments("2024-05-17T13:45:31+05:30", 2024L, 5, 17, 13, 45, "31", 330)]
    [Arguments("2024-05-17T13:45:59-14:00", 2024L, 5, 17, 13, 45, "59", -840)]
    [Arguments("2024-05-17T13:45:59+14:00", 2024L, 5, 17, 13, 45, "59", 840)]
    [Arguments("2024-05-17T23:59:59-00:00", 2024L, 5, 17, 23, 59, "59", 0)]
    [Arguments("2024-02-29T10:20:30", 2024L, 2, 29, 10, 20, "30", null)]
    [Arguments("2000-02-29T10:20:30Z", 2000L, 2, 29, 10, 20, "30", 0)]
    [Arguments("0001-01-01T00:00:00", 1L, 1, 1, 0, 0, "0", null)]
    [Arguments("9999-12-31T23:59:59Z", 9999L, 12, 31, 23, 59, "59", 0)]
    [Arguments("2024-12-31T24:00:00", 2025L, 1, 1, 0, 0, "0", null)]
    [Arguments("2024-02-28T24:00:00Z", 2024L, 2, 29, 0, 0, "0", 0)]
    [Arguments("2023-02-28T24:00:00", 2023L, 3, 1, 0, 0, "0", null)]
    [Arguments("2024-05-17T13:45:30.5", 2024L, 5, 17, 13, 45, "30.5", null)]
    public async Task Parse_DateTime_AcceptsValidForms(
        string lexical,
        long year,
        int month,
        int day,
        int hour,
        int minute,
        string second,
        int? offset
    )
    {
        var result = XsdDateTime.Parse(lexical.AsSpan(), XsdDateTimeKind.DateTime, XsdVersion.V11);

        await Assert.That(result.Success).IsTrue();
        var value = result.Value;
        await Assert.That(value.Year).IsEqualTo(year);
        await Assert.That(value.Month).IsEqualTo(month);
        await Assert.That(value.Day).IsEqualTo(day);
        await Assert.That(value.Hour).IsEqualTo(hour);
        await Assert.That(value.Minute).IsEqualTo(minute);
        await Assert.That(value.Second.ToString()).IsEqualTo(second);
        await Assert.That(value.TimezoneOffsetMinutes).IsEqualTo(offset);
    }

    [Test]
    [Arguments("")]
    [Arguments("2024-01-01T00:00:0")]
    [Arguments("2024-01-01T00:00:000")]
    [Arguments("2024-01-01 00:00:00")]
    [Arguments("2024-13-01T00:00:00")]
    [Arguments("2024-00-01T00:00:00")]
    [Arguments("2024-01-32T00:00:00")]
    [Arguments("2024-01-00T00:00:00")]
    [Arguments("2023-02-29T00:00:00")]
    [Arguments("1900-02-29T00:00:00")]
    [Arguments("2024-04-31T00:00:00")]
    [Arguments("2024-01-01T25:00:00")]
    [Arguments("2024-01-01T24:00:01")]
    [Arguments("2024-01-01T24:01:00")]
    [Arguments("2024-01-01T00:60:00")]
    [Arguments("2024-01-01T00:00:60")]
    [Arguments("2024-01-01T00:00:00z")]
    [Arguments("2024-01-01T00:00:00+14:01")]
    [Arguments("2024-01-01T00:00:00+15:00")]
    [Arguments("2024-01-01T00:00:00+05:60")]
    [Arguments("2024-01-01T00:00:00+0530")]
    [Arguments("2024-01-01T00:00:00+05-30")]
    [Arguments("2024-01-01T00:00:00 ")]
    [Arguments("2024-01-01T00:00:00+05:3")]
    [Arguments("2024-1-01T00:00:00")]
    [Arguments("202-01-01T00:00:00")]
    [Arguments("02024-01-01T00:00:00")]
    [Arguments("2024-01-01T0a:00:00")]
    [Arguments("2024/01/01T00:00:00")]
    [Arguments("a024-01-01T00:00:00")]
    [Arguments("2024-01-01T00;00:00")]
    public async Task Parse_DateTime_RejectsInvalidForms(string lexical)
    {
        var result = XsdDateTime.Parse(lexical.AsSpan(), XsdDateTimeKind.DateTime, XsdVersion.V11);

        await Assert.That(result.Success).IsFalse();
    }

    [Test]
    [Arguments("0000-01-01T00:00:00", XsdVersion.V10, false)]
    [Arguments("0000-01-01T00:00:00", XsdVersion.V11, true)]
    [Arguments("-0001-12-31T24:00:00", XsdVersion.V10, true)]
    [Arguments("-0001-12-31T24:00:00", XsdVersion.V11, true)]
    [Arguments("2024-01-01T00:00:00", XsdVersion.V10, true)]
    public async Task Parse_DateTime_FollowsTheVersion(string lexical, XsdVersion version, bool success)
    {
        var result = XsdDateTime.Parse(lexical.AsSpan(), XsdDateTimeKind.DateTime, version);

        await Assert.That(result.Success).IsEqualTo(success);
    }
}
