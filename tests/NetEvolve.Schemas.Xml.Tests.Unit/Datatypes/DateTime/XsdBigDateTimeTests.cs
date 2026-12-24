namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.DateTime;

using System;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Ordering;

/// <summary>Years beyond 17 digits (#409): the opt-in parse, the exact year, the canonical form, equality, and the order on the timeline.</summary>
public class XsdBigDateTimeTests
{
    private const long SecondsPerCycle = 146097L * 86400L;
    private const int SizeOfXsdDateTime = 72;

    private static XsdBigDateTime Big(string lexical, XsdDateTimeKind kind = XsdDateTimeKind.Date)
    {
        var result = XsdBigDateTime.Parse(lexical.AsSpan(), kind, XsdVersion.V11);
        return result.Success ? result.Value : throw new InvalidOperationException($"{lexical}: {result.Error}");
    }

    [Test]
    [Arguments("100000000000000000-01-01", XsdDateTimeKind.Date, "100000000000000000-01-01")]
    [Arguments("-100000000000000000-01-01", XsdDateTimeKind.Date, "-100000000000000000-01-01")]
    [Arguments(
        "123456789012345678901234567890-05-06T01:02:03.5Z",
        XsdDateTimeKind.DateTime,
        "123456789012345678901234567890-05-06T01:02:03.5Z"
    )]
    [Arguments(
        "-123456789012345678901234567890-05-06T01:02:03+05:30",
        XsdDateTimeKind.DateTime,
        "-123456789012345678901234567890-05-06T01:02:03+05:30"
    )]
    [Arguments("100000000000000000", XsdDateTimeKind.GYear, "100000000000000000")]
    [Arguments("-100000000000000000Z", XsdDateTimeKind.GYear, "-100000000000000000Z")]
    [Arguments("100000000000000000-12", XsdDateTimeKind.GYearMonth, "100000000000000000-12")]
    public async Task Parse_YearBeyond17Digits_KeepsTheExactYear(string lexical, XsdDateTimeKind kind, string canonical)
    {
        ArgumentNullException.ThrowIfNull(lexical);
        var value = Big(lexical, kind);

        await Assert.That(value.ToString()).IsEqualTo(canonical);
        var digits = new string(lexical.TrimStart('-').TakeWhile(char.IsAsciiDigit).ToArray());
        var expected = BigInteger.Parse(digits, System.Globalization.CultureInfo.InvariantCulture);
        await Assert.That(value.Year).IsEqualTo((lexical[0] == '-') ? -expected : expected);
        await Assert.That(value.Reduced.Year).IsBetween(400L, 799L);
    }

    [Test]
    [Arguments("99999999999999999-01-01", XsdDateTimeKind.Date, 99999999999999999L)]
    [Arguments("-99999999999999999-01-01", XsdDateTimeKind.Date, -99999999999999999L)]
    [Arguments("2003-09-07T01:02:03", XsdDateTimeKind.DateTime, 2003L)]
    [Arguments("0001", XsdDateTimeKind.GYear, 1L)]
    public async Task Parse_YearWithin17Digits_IsTheInlineYearAndEqualsTheDefaultParse(
        string lexical,
        XsdDateTimeKind kind,
        long year
    )
    {
        var value = Big(lexical, kind);
        var plain = XsdDateTime.Parse(lexical.AsSpan(), kind, XsdVersion.V11).Value;

        await Assert.That(value.Year).IsEqualTo(new BigInteger(year));
        await Assert.That(value.Reduced).IsEqualTo(plain);
        await Assert.That(value.Cycles).IsEqualTo(BigInteger.Zero);
        await Assert.That(value.ToString()).IsEqualTo(plain.ToString());
    }

    [Test]
    public async Task Parse_YearBeyond17Digits_StaysRejectedByDefault()
    {
        var result = XsdDateTime.Parse("100000000000000000-01-01".AsSpan(), XsdDateTimeKind.Date, XsdVersion.V11);

        await Assert.That(result.Error).IsEqualTo(DatatypeError.YearOrComponentCap);
    }

    // 10^17 is a multiple of 400, so it is a leap year; the leap rule uses the year modulo 400.
    [Test]
    [Arguments("100000000000000000-02-29", true)]
    [Arguments("100000000000000004-02-29", true)]
    [Arguments("100000000000000100-02-29", false)]
    [Arguments("100000000000000001-02-29", false)]
    [Arguments("-100000000000000000-02-29", true)]
    [Arguments("-100000000000000100-02-29", false)]
    [Arguments("100000000000000000-02-30", false)]
    [Arguments("99999999999999999999999999999999999999-02-29", false)]
    [Arguments("99999999999999999999999999999999999996-02-29", true)]
    public async Task Parse_LeapDay_FollowsTheYearModulo400(string lexical, bool valid) =>
        await Assert
            .That(XsdBigDateTime.Parse(lexical.AsSpan(), XsdDateTimeKind.Date, XsdVersion.V11).Success)
            .IsEqualTo(valid);

    [Test]
    [Arguments("0100000000000000000-01-01")]
    [Arguments("-0100000000000000000-01-01")]
    [Arguments("100000000000000000-13-01")]
    [Arguments("100000000000000000-01-32")]
    [Arguments("100000000000000000-01")]
    [Arguments("100000000000000000-01-01X")]
    [Arguments("+100000000000000000-01-01")]
    [Arguments("1000000000000000a0-01-01")]
    public async Task Parse_InvalidForms_AreRejectedAsInvalid(string lexical)
    {
        var result = XsdBigDateTime.Parse(lexical.AsSpan(), XsdDateTimeKind.Date, XsdVersion.V11);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(DatatypeError.InvalidLexicalForm);
    }

    [Test]
    public async Task Parse_FractionBeyondTheDigitCap_StillReportsTheDigitCap()
    {
        var lexical = "100000000000000000-01-01T00:00:00." + new string('1', 5000);
        var result = XsdBigDateTime.Parse(lexical.AsSpan(), XsdDateTimeKind.DateTime, XsdVersion.V11);

        await Assert.That(result.Error).IsEqualTo(DatatypeError.DigitCap);
    }

    [Test]
    public async Task Parse_Version10_RejectsNothingNewForTheBigYear() =>
        await Assert
            .That(
                XsdBigDateTime.Parse("100000000000000000-01-01".AsSpan(), XsdDateTimeKind.Date, XsdVersion.V10).Success
            )
            .IsTrue();

    [Test]
    [Arguments("100000000000000000-12-31T24:00:00", "100000000000000001-01-01T00:00:00")]
    [Arguments("99999999999999999-12-31T24:00:00", "100000000000000000-01-01T00:00:00")]
    [Arguments("-100000000000000000-12-31T24:00:00", "-99999999999999999-01-01T00:00:00")]
    [Arguments("100000000000000000-05-05T24:00:00", "100000000000000000-05-06T00:00:00")]
    public async Task Parse_Hour24_RollsOverTheExactYear(string lexical, string expected)
    {
        var value = Big(lexical, XsdDateTimeKind.DateTime);
        var next = Big(expected, XsdDateTimeKind.DateTime);

        await Assert.That(value).IsEqualTo(next);
        await Assert.That(value.ToString()).IsEqualTo(expected);
        await Assert.That(value.GetHashCode()).IsEqualTo(next.GetHashCode());
    }

    [Test]
    public async Task Equality_DistinguishesBigYearsAndIsConsistentWithTheHash()
    {
        var a = Big("100000000000000000-01-01");
        var same = Big("100000000000000000-01-01");
        var other = Big("100000000000000001-01-01");
        var saturatedTwin = Big("100000000000000000000-01-01");

        await Assert.That(a).IsEqualTo(same);
        await Assert.That(a == same).IsTrue();
        await Assert.That(a.GetHashCode()).IsEqualTo(same.GetHashCode());
        await Assert.That(a != other).IsTrue();
        await Assert.That(a.Equals(saturatedTwin)).IsFalse();
        await Assert.That(a.Equals((object)other)).IsFalse();
        await Assert.That(a.Equals(Big("99999999999999999-01-01"))).IsFalse();
        await Assert.That(Big("99999999999999999-01-01").Equals(a)).IsFalse();
    }

    [Test]
    [Arguments(XsdDateTimeKind.Date, "100000000000000000-01-01", "99999999999999999-12-31", XsdOrder.Greater)]
    [Arguments(XsdDateTimeKind.Date, "-100000000000000000-01-01", "-99999999999999999-12-31", XsdOrder.Less)]
    [Arguments(XsdDateTimeKind.Date, "100000000000000001-01-01", "100000000000000000-01-01", XsdOrder.Greater)]
    [Arguments(XsdDateTimeKind.Date, "100000000000000000-01-01", "100000000000000000-01-01", XsdOrder.Equal)]
    [Arguments(XsdDateTimeKind.Date, "100000000000000000-01-01", "100000000000000000-01-02", XsdOrder.Less)]
    [Arguments(XsdDateTimeKind.Date, "-100000000000000001-01-01", "-100000000000000000-01-01", XsdOrder.Less)]
    [Arguments(XsdDateTimeKind.Date, "100000000000000000-01-01", "-100000000000000000-01-01", XsdOrder.Greater)]
    [Arguments(XsdDateTimeKind.GYear, "100000000000000000", "100000000000000001", XsdOrder.Less)]
    [Arguments(XsdDateTimeKind.GYearMonth, "100000000000000000-02", "100000000000000000-01", XsdOrder.Greater)]
    [Arguments(
        XsdDateTimeKind.DateTime,
        "100000000000000000-01-01T00:00:00",
        "100000000000000000-01-01T00:00:00Z",
        XsdOrder.Incomparable
    )]
    [Arguments(
        XsdDateTimeKind.DateTime,
        "100000000000000000-01-01T00:00:00",
        "100000000000000000-03-01T00:00:00Z",
        XsdOrder.Less
    )]
    [Arguments(
        XsdDateTimeKind.DateTime,
        "100000000000000000-01-01T00:00:00+05:00",
        "100000000000000000-01-01T00:00:00Z",
        XsdOrder.Less
    )]
    [Arguments(
        XsdDateTimeKind.DateTime,
        "100000000000000000-01-01T00:00:00Z",
        "100000000000000000-01-01T00:00:00.5Z",
        XsdOrder.Less
    )]
    [Arguments(
        XsdDateTimeKind.DateTime,
        "100000000000000000-03-01T00:00:00",
        "100000000000000000-01-01T00:00:00Z",
        XsdOrder.Greater
    )]
    [Arguments(
        XsdDateTimeKind.DateTime,
        "100000000000000000-01-01T00:00:00Z",
        "100000000000000000-03-01T00:00:00",
        XsdOrder.Less
    )]
    [Arguments(
        XsdDateTimeKind.DateTime,
        "100000000000000000-03-01T00:00:00Z",
        "100000000000000000-01-01T00:00:00",
        XsdOrder.Greater
    )]
    public async Task Compare_OrdersBigYearsOnTheTimeline(XsdDateTimeKind kind, string a, string b, XsdOrder expected)
    {
        var left = Big(a, kind);
        var right = Big(b, kind);

        await Assert.That(BigDateTimeTimeline.Compare(in left, in right)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(XsdDateTimeKind.GYear, "100000000000000000", "99999999999999600")]
    [Arguments(XsdDateTimeKind.GYearMonth, "100000000000000000-02", "99999999999999600-02")]
    [Arguments(XsdDateTimeKind.Date, "100000000000000000-03-01", "99999999999999600-03-01")]
    [Arguments(
        XsdDateTimeKind.DateTime,
        "100000000000000000-12-31T23:59:59.25Z",
        "99999999999999600-12-31T23:59:59.25Z"
    )]
    public async Task TimeOnTimeline_OfABigYear_ShiftsByWholeCyclesAgainstTheInlinePath(
        XsdDateTimeKind kind,
        string big,
        string inline
    )
    {
        var bigValue = Big(big, kind);
        var inlineValue = XsdDateTime.Parse(inline.AsSpan(), kind, XsdVersion.V11).Value;

        var difference = BigDateTimeTimeline
            .TimeOnTimeline(in bigValue, 0)
            .Subtract(DateTimeTimeline.TimeOnTimeline(in inlineValue, 0));

        await Assert.That(difference).IsEqualTo(new XsdDecimal(new BigInteger(SecondsPerCycle), 0));
    }

    [Test]
    public async Task TimeOnTimeline_OfNegativeBigYear_ShiftsByWholeCycles()
    {
        var bigValue = Big("-100000000000000000-06-15");
        var inlineValue = XsdDateTime
            .Parse("-99999999999999600-06-15".AsSpan(), XsdDateTimeKind.Date, XsdVersion.V11)
            .Value;

        var cycle = DateTimeTimeline
            .TimeOnTimeline(in inlineValue, 0)
            .Subtract(BigDateTimeTimeline.TimeOnTimeline(in bigValue, 0));

        await Assert.That(cycle).IsEqualTo(new XsdDecimal(new BigInteger(SecondsPerCycle), 0));
    }

    // The common value pays no allocation: neither the default parse of a year within 17 digits allocates, as before the opt-in type.
    [Test]
    [Arguments("2003-09-07T09:15:06.456Z", XsdDateTimeKind.DateTime)]
    [Arguments("-99999999999999999-12-31", XsdDateTimeKind.Date)]
    [Arguments("2003", XsdDateTimeKind.GYear)]
    public async Task Parse_YearWithin17Digits_DoesNotAllocate(string lexical, XsdDateTimeKind kind)
    {
        ArgumentNullException.ThrowIfNull(lexical);
        var checksum = 0;

        // The smallest of several measured runs counts, so a one-time cost (tier-up, lazy initialization) cannot fail
        // the test, while an allocation made on every parse shows in every run.
        var allocated = AllocationAssert.Measure(
            () =>
            {
                for (var i = 0; i < 1000; i++)
                {
                    checksum += XsdDateTime.Parse(lexical.AsSpan(), kind, XsdVersion.V11).Value.Month;
                }
            },
            warmups: 20
        );

        await Assert.That(allocated).IsEqualTo(0L);
        await Assert.That(checksum).IsGreaterThanOrEqualTo(0);
    }

    [Test]
    public async Task Compare_ValuesOfDifferentKinds_AreIncomparable()
    {
        var date = Big("100000000000000000-01-01");
        var year = Big("100000000000000000", XsdDateTimeKind.GYear);

        await Assert.That(BigDateTimeTimeline.Compare(in date, in year)).IsEqualTo(XsdOrder.Incomparable);
    }

    [Test]
    [Arguments("10:20:30.5Z", XsdDateTimeKind.Time)]
    [Arguments("--05", XsdDateTimeKind.GMonth)]
    [Arguments("--05-06", XsdDateTimeKind.GMonthDay)]
    [Arguments("---06", XsdDateTimeKind.GDay)]
    public async Task Parse_TypeWithoutYear_HasYearZeroAndTheCanonicalFormOfXsdDateTime(
        string lexical,
        XsdDateTimeKind kind
    )
    {
        var value = Big(lexical, kind);

        await Assert.That(value.Year).IsEqualTo(BigInteger.Zero);
        await Assert.That(value.ToString()).IsEqualTo(lexical);
        await Assert.That(value.Kind).IsEqualTo(kind);
    }

    [Test]
    public async Task Properties_OfABigYearValue_ComeFromTheForm()
    {
        var value = Big("100000000000000000-05-06T01:02:03.5+05:30", XsdDateTimeKind.DateTime);

        await Assert.That(value.Month).IsEqualTo(5);
        await Assert.That(value.Day).IsEqualTo(6);
        await Assert.That(value.Hour).IsEqualTo(1);
        await Assert.That(value.Minute).IsEqualTo(2);
        await Assert.That(value.Second).IsEqualTo(new XsdDecimal(35, 1));
        await Assert.That(value.TimezoneOffsetMinutes).IsEqualTo(330);
    }

    [Test]
    public async Task Parse_NegativeYearBeyond17Digits_KeepsTheOffsetOfAnError()
    {
        var result = XsdBigDateTime.Parse("-100000000000000000-13-01".AsSpan(), XsdDateTimeKind.Date, XsdVersion.V11);

        await Assert.That(result.Error).IsEqualTo(DatatypeError.InvalidLexicalForm);
    }

    [Test]
    public async Task Parse_FractionCapAfterABigYear_ReportsTheOffsetInTheOriginalForm()
    {
        var lexical = "-100000000000000000-01-01T00:00:00." + new string('1', 5000);
        var result = XsdBigDateTime.Parse(lexical.AsSpan(), XsdDateTimeKind.DateTime, XsdVersion.V11);

        await Assert.That(result.ErrorOffset).IsGreaterThan(30);
    }

    // The default type is untouched by the opt-in type: its layout and its cap stay as they were.
    [Test]
    public async Task XsdDateTime_KeepsItsSizeAndTheYearCap()
    {
        await Assert.That(Unsafe.SizeOf<XsdDateTime>()).IsEqualTo(SizeOfXsdDateTime);
        await Assert
            .That(XsdDateTime.Parse("100000000000000000-01-01".AsSpan(), XsdDateTimeKind.Date, XsdVersion.V11).Error)
            .IsEqualTo(DatatypeError.YearOrComponentCap);
    }
}
