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
    [Arguments("2024-05-17T13:45:30.1234567+05:30", 2024L, 5, 17, 13, 45, "30.1234567", 330)]
    [Arguments("2024-05-17T13:45:30.1234567-05:30", 2024L, 5, 17, 13, 45, "30.1234567", -330)]
    [Arguments("2024-05-17T13:45:30.1234567Z", 2024L, 5, 17, 13, 45, "30.1234567", 0)]
    [Arguments("2024-05-17T13:45:30.1234567", 2024L, 5, 17, 13, 45, "30.1234567", null)]
    [Arguments("2024-05-17T13:45:30.5Z", 2024L, 5, 17, 13, 45, "30.5", 0)]
    [Arguments("2024-05-17T13:45:30.50Z", 2024L, 5, 17, 13, 45, "30.5", 0)]
    [Arguments("2024-05-17T13:45:30.000", 2024L, 5, 17, 13, 45, "30", null)]
    [Arguments("2024-05-17T13:45:00.000+14:00", 2024L, 5, 17, 13, 45, "0", 840)]
    [Arguments("2024-05-17T13:45:00.001-14:00", 2024L, 5, 17, 13, 45, "0.001", -840)]
    [Arguments("2024-05-17T13:45:59.999999999+00:00", 2024L, 5, 17, 13, 45, "59.999999999", 0)]
    [Arguments("2024-05-17T13:45:59.12345678901234567", 2024L, 5, 17, 13, 45, "59.12345678901234567", null)]
    [Arguments("2024-05-17T13:45:59.123456789012345678Z", 2024L, 5, 17, 13, 45, "59.123456789012345678", 0)]
    [Arguments("2024-05-17T13:45:59.1234567890123456789Z", 2024L, 5, 17, 13, 45, "59.1234567890123456789", 0)]
    [Arguments("2024-02-29T00:00:00.0Z", 2024L, 2, 29, 0, 0, "0", 0)]
    [Arguments("2024-12-31T24:00:00.000", 2025L, 1, 1, 0, 0, "0", null)]
    public async Task Parse_DateTime_AcceptsFractionForms(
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
    [Arguments("2024-05-17T13:45:30.", DatatypeError.InvalidLexicalForm, 20)]
    [Arguments("2024-05-17T13:45:30.Z", DatatypeError.InvalidLexicalForm, 20)]
    [Arguments("2024-05-17T13:45:30.1234567+05:3", DatatypeError.InvalidLexicalForm, 31)]
    [Arguments("2024-05-17T13:45:30.1234567+0530", DatatypeError.InvalidLexicalForm, 30)]
    [Arguments("2024-05-17T13:45:30.1234567+15:00", DatatypeError.InvalidLexicalForm, 33)]
    [Arguments("2024-05-17T13:45:30.1234567+05:60", DatatypeError.InvalidLexicalForm, 33)]
    [Arguments("2024-05-17T13:45:30.1234567z", DatatypeError.InvalidLexicalForm, 27)]
    [Arguments("2024-05-17T13:45:30.1234567ZZ", DatatypeError.InvalidLexicalForm, 28)]
    [Arguments("2024-05-17T13:45:30.12a4567", DatatypeError.InvalidLexicalForm, 22)]
    [Arguments("2024-05-17T13:45:30,1234567", DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("2024-05-17T13:45:30..5", DatatypeError.InvalidLexicalForm, 20)]
    [Arguments("2024-05-17T13:45:30.5.5", DatatypeError.InvalidLexicalForm, 21)]
    [Arguments("2024-05-17T13:45:60.5", DatatypeError.InvalidLexicalForm, 17)]
    [Arguments("2024-05-17T24:00:00.5", DatatypeError.InvalidLexicalForm, 17)]
    [Arguments("2024-05-17T24:01:00.0", DatatypeError.InvalidLexicalForm, 17)]
    [Arguments("2023-02-29T13:45:30.5", DatatypeError.InvalidLexicalForm, 10)]
    [Arguments("2024-05-17T13:45:30.1234567 ", DatatypeError.InvalidLexicalForm, 27)]
    public async Task Parse_DateTime_RejectsFractionForms(string lexical, DatatypeError error, int offset)
    {
        var result = XsdDateTime.Parse(lexical.AsSpan(), XsdDateTimeKind.DateTime, XsdVersion.V11);
        var general = XsdDateTime.ParseGeneral(lexical.AsSpan(), XsdDateTimeKind.DateTime, XsdVersion.V11);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(error);
        await Assert.That(result.ErrorOffset).IsEqualTo(offset);
        await Assert.That(general.Error).IsEqualTo(error);
        await Assert.That(general.ErrorOffset).IsEqualTo(offset);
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
