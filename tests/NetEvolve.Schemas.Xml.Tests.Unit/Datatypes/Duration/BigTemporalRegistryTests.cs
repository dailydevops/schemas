namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Duration;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Duration;

/// <summary>The opt-in registry over the big temporal types and the public order and addition (#2434).</summary>
public class BigTemporalRegistryTests
{
    private const string BigYear = "100000000000000000";

    [Test]
    [Arguments("duration", "P100000000000000000000Y")]
    [Arguments("yearMonthDuration", "P100000000000000000000Y1M")]
    [Arguments("dayTimeDuration", "P1DT1S")]
    [Arguments("dateTime", "100000000000000000000-01-01T00:00:00")]
    [Arguments("dateTimeStamp", "100000000000000000000-01-01T00:00:00Z")]
    [Arguments("date", "100000000000000000000-01-01")]
    [Arguments("time", "01:02:03")]
    [Arguments("gYear", "100000000000000000000")]
    [Arguments("gYearMonth", "100000000000000000000-02")]
    [Arguments("gMonth", "--02")]
    [Arguments("gMonthDay", "--02-29")]
    [Arguments("gDay", "---31")]
    public async Task For_Unbounded_AcceptsValuesBeyondTheCap(string name, string lexical)
    {
        var type = BuiltInDatatypes.For(XsdVersion.V11, unboundedTemporal: true).Get(name);

        using (Assert.Multiple())
        {
            await Assert.That(type.Name).IsEqualTo(name);
            await Assert.That(type.Validate(lexical.AsSpan()).IsValid).IsTrue();
        }
    }

    [Test]
    [Arguments("yearMonthDuration", "P100000000000000000000Y1D")]
    [Arguments("yearMonthDuration", "PT1S")]
    [Arguments("dayTimeDuration", "P100000000000000000000Y")]
    [Arguments("dayTimeDuration", "P1M")]
    [Arguments("dateTimeStamp", "100000000000000000000-01-01T00:00:00")]
    public async Task For_Unbounded_KeepsTheRestrictions(string name, string lexical)
    {
        var type = BuiltInDatatypes.For(XsdVersion.V11, unboundedTemporal: true).Get(name);

        await Assert.That(type.Validate(lexical.AsSpan()).IsValid).IsFalse();
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task For_Unbounded_HasTheSameTypesAndIsCached(XsdVersion version)
    {
        var plain = BuiltInDatatypes.For(version);
        var big = BuiltInDatatypes.For(version, unboundedTemporal: true);

        using (Assert.Multiple())
        {
            await Assert.That(big.All.Count).IsEqualTo(plain.All.Count);
            await Assert.That(BuiltInDatatypes.For(version, unboundedTemporal: true)).IsSameReferenceAs(big);
            await Assert.That(BuiltInDatatypes.For(version, unboundedTemporal: false)).IsSameReferenceAs(plain);
            await Assert.That(plain.Get("duration") is IDatatypeDescriptor<XsdDuration>).IsTrue();
            await Assert.That(plain.Get("duration").Validate($"P{BigYear}0Y".AsSpan()).IsValid).IsFalse();
        }
    }

    [Test]
    public async Task For_Unbounded_UndefinedVersion_Throws() =>
        await Assert
            .That(() => BuiltInDatatypes.For((XsdVersion)7, unboundedTemporal: true))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    [Arguments("P100000000000000000000M", "P100000000000000000001M", XsdOrder.Less)]
    [Arguments("P100000000000000000000Y", "P1200000000000000000000M", XsdOrder.Equal)]
    [Arguments("P1M", "P30D", XsdOrder.Incomparable)]
    public async Task Duration_Compare_UsesThePartialOrder(string left, string right, XsdOrder expected)
    {
        var a = XsdBigDuration.Parse(left.AsSpan()).Value;
        var b = XsdBigDuration.Parse(right.AsSpan()).Value;

        await Assert.That(XsdBigDuration.Compare(in a, in b)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("100000000000000000000-01-01T00:00:00", "100000000000000000000-01-02T00:00:00", XsdOrder.Less)]
    [Arguments("100000000000000000000-01-01T00:00:00Z", "100000000000000000000-01-01T00:00:00", XsdOrder.Incomparable)]
    public async Task DateTime_Compare_UsesTheTimeline(string left, string right, XsdOrder expected)
    {
        var a = Parse(left);
        var b = Parse(right);

        await Assert.That(XsdBigDateTime.Compare(in a, in b)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("100000000000000000000-01-31T00:00:00Z", "P1M1D", "100000000000000000000-03-01T00:00:00Z")]
    [Arguments("2000-01-01T00:00:00", "P100000000000000000000Y", "100000000000000002000-01-01T00:00:00")]
    public async Task DateTime_Add_AddsMonthsThenSeconds(string start, string duration, string expected)
    {
        var value = Parse(start);
        var offset = XsdBigDuration.Parse(duration.AsSpan()).Value;

        await Assert.That(value.Add(in offset).ToString()).IsEqualTo(expected);
    }

    [Test]
    public async Task DateTime_Add_OtherKind_Throws()
    {
        var date = XsdBigDateTime.Parse("2000-01-01".AsSpan(), XsdDateTimeKind.Date, XsdVersion.V11).Value;

        await Assert.That(() => date.Add(default)).Throws<InvalidOperationException>();
    }

    private static XsdBigDateTime Parse(string lexical) =>
        XsdBigDateTime.Parse(lexical.AsSpan(), XsdDateTimeKind.DateTime, XsdVersion.V11).Value;
}
