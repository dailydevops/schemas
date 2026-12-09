namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Duration;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.Xml.Datatypes.Ordering;

/// <summary>The partial order of <see cref="XsdBigDuration"/> and its addition to <see cref="XsdBigDateTime"/> at and beyond the 17-digit cap (#2400).</summary>
public class XsdBigDurationOrderTests
{
    private static XsdBigDuration Dur(string lexical)
    {
        var result = XsdBigDuration.Parse(lexical.AsSpan());
        return result.Success ? result.Value : throw new InvalidOperationException($"{lexical}: {result.Error}");
    }

    private static XsdBigDateTime Moment(string lexical)
    {
        var result = XsdBigDateTime.Parse(lexical.AsSpan(), XsdDateTimeKind.DateTime, XsdVersion.V11);
        return result.Success ? result.Value : throw new InvalidOperationException($"{lexical}: {result.Error}");
    }

    [Test]
    [Arguments("P1Y", "P12M", XsdOrder.Equal)]
    [Arguments("P1Y", "P365D", XsdOrder.Incomparable)]
    [Arguments("P1Y", "P364D", XsdOrder.Greater)]
    [Arguments("P1M", "P32D", XsdOrder.Less)]
    [Arguments("P100000000000000000M", "P99999999999999999M", XsdOrder.Greater)]
    [Arguments("P100000000000000000M", "P99999999999999999D", XsdOrder.Greater)]
    [Arguments("-P100000000000000000M", "-P99999999999999999D", XsdOrder.Less)]
    [Arguments("P8333333333333333Y4M", "P100000000000000000M", XsdOrder.Equal)]
    [Arguments("P100000000000000000M", "P100000000000000000M1D", XsdOrder.Less)]
    [Arguments("P100000000000000000M", "P99999999999999999M31D", XsdOrder.Incomparable)]
    public async Task Compare_FollowsThePartialOrder(string a, string b, XsdOrder expected)
    {
        var left = Dur(a);
        var right = Dur(b);

        await Assert.That(DurationOrder.Compare(in left, in right)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("2000-01-31T00:00:00Z", "P1M", "2000-02-29T00:00:00Z")]
    [Arguments("99999999999999999-12-31T00:00:00Z", "P1D", "100000000000000000-01-01T00:00:00Z")]
    [Arguments("100000000000000000-01-01T00:00:00Z", "-P1D", "99999999999999999-12-31T00:00:00Z")]
    [Arguments("100000000000000000-01-31T00:00:00Z", "P1M", "100000000000000000-02-29T00:00:00Z")]
    [Arguments("100000000000000000-01-31T00:00:00Z", "P1Y1M", "100000000000000001-02-28T00:00:00Z")]
    [Arguments("100000000000000000-12-31T23:59:59Z", "PT1S", "100000000000000001-01-01T00:00:00Z")]
    [Arguments("100000000000000000-01-01T00:00:00Z", "-PT1S", "99999999999999999-12-31T23:59:59Z")]
    [Arguments(
        "99999999999999999-11-30T00:00:00Z",
        "P1000000000000000000000Y",
        "1000099999999999999999-11-30T00:00:00Z"
    )]
    [Arguments(
        "100000000000000000-01-01T00:00:00Z",
        "-P1000000000000000000000Y",
        "-999900000000000000000-01-01T00:00:00Z"
    )]
    [Arguments(
        "123456789012345678901234567890-05-06T01:02:03Z",
        "P1Y2M",
        "123456789012345678901234567891-07-06T01:02:03Z"
    )]
    public async Task Add_AddsMonthsThenSecondsExactly(string start, string duration, string expected)
    {
        var value = Moment(start);
        var d = Dur(duration);

        var result = BigDateTimeTimeline.Add(in d, in value);

        await Assert.That(result.ToString()).IsEqualTo(expected);
        await Assert.That(result).IsEqualTo(Moment(expected));
    }
}
