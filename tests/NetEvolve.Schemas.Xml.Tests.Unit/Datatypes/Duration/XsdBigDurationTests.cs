namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Duration;

using System;
using System.Globalization;
using System.Numerics;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Duration;

/// <summary>Month counts beyond 17 digits (#409): the opt-in parse, the exact month count, the canonical form, and equality.</summary>
public class XsdBigDurationTests
{
    private static BigInteger Months(string digits) => BigInteger.Parse(digits, CultureInfo.InvariantCulture);

    private static XsdBigDuration Big(string lexical, DurationKind kind = DurationKind.Duration)
    {
        var result = XsdBigDuration.Parse(lexical.AsSpan(), kind);
        return result.Success ? result.Value : throw new InvalidOperationException($"{lexical}: {result.Error}");
    }

    [Test]
    [Arguments("P100000000000000000Y", "1200000000000000000", "P100000000000000000Y")]
    [Arguments("-P100000000000000000Y", "-1200000000000000000", "-P100000000000000000Y")]
    [Arguments("P100000000000000000M", "100000000000000000", "P8333333333333333Y4M")]
    [Arguments(
        "P123456789012345678901234567890M",
        "123456789012345678901234567890",
        "P10288065751028806575102880657Y6M"
    )]
    [Arguments("P100000000000000000Y100000000000000000M", "1300000000000000000", "P108333333333333333Y4M")]
    [Arguments("P100000000000000000Y5M", "1200000000000000005", "P100000000000000000Y5M")]
    [Arguments("P5Y100000000000000000M", "100000000000000060", "P8333333333333338Y4M")]
    public async Task Parse_MonthCountBeyondTheCap_KeepsTheExactCount(string lexical, string months, string canonical)
    {
        var value = Big(lexical);

        await Assert.That(value.Months).IsEqualTo(Months(months));
        await Assert.That(value.ToString()).IsEqualTo(canonical);
        await Assert.That(value.Seconds.Sign).IsEqualTo(0);
    }

    [Test]
    public async Task Parse_BigMonthsWithTime_KeepsSecondsAndSign()
    {
        var value = Big("-P100000000000000000Y2DT3H4M5.5S");

        await Assert.That(value.Months).IsEqualTo(-Months("1200000000000000000"));
        await Assert.That(value.Seconds.ToString()).IsEqualTo("-183845.5");
        await Assert.That(value.ToString()).IsEqualTo("-P100000000000000000Y2DT3H4M5.5S");
    }

    [Test]
    [Arguments("P1Y2M3DT4H5M6.7S", "P1Y2M3DT4H5M6.7S")]
    [Arguments("PT0S", "PT0S")]
    [Arguments("-P17M", "-P1Y5M")]
    [Arguments("P99999999999999999Y", "P99999999999999999Y")]
    [Arguments("P000000000000000000001Y", "P1Y")]
    public async Task Parse_WithinTheCap_EqualsTheDefaultParse(string lexical, string canonical)
    {
        var plain = XsdDuration.Parse(lexical.AsSpan()).Value;
        var value = Big(lexical);

        await Assert.That(value.Months).IsEqualTo(new BigInteger(plain.Months));
        await Assert.That(value.Seconds).IsEqualTo(plain.Seconds);
        await Assert.That(value.ToString()).IsEqualTo(canonical);
    }

    [Test]
    public async Task Parse_WithinTheCap_DoesNotAllocate()
    {
        const string Lexical = "P1Y2M3DT4H5M6.7S";
        _ = Big(Lexical);
        var ok = false;
        var allocated = AllocationAssert.Measure(
            () =>
            {
                for (var i = 0; i < 100; i++)
                {
                    ok = XsdBigDuration.Parse(Lexical.AsSpan()).Success;
                }
            },
            warmups: 20
        );

        await Assert.That(ok).IsTrue();
        await Assert.That(allocated).IsEqualTo(0L);
    }

    [Test]
    [Arguments("P100000000000000000D", DatatypeError.YearOrComponentCap, 1)]
    [Arguments("PT100000000000000000H", DatatypeError.YearOrComponentCap, 2)]
    [Arguments("PT100000000000000000M", DatatypeError.YearOrComponentCap, 2)]
    [Arguments("PT100000000000000000S", DatatypeError.YearOrComponentCap, 2)]
    [Arguments("P1Y100000000000000000D", DatatypeError.YearOrComponentCap, 3)]
    [Arguments("PT1H100000000000000000M", DatatypeError.YearOrComponentCap, 4)]
    [Arguments("P100000000000000000Y1M2Y", DatatypeError.InvalidLexicalForm, 23)]
    [Arguments("P100000000000000000", DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P100000000000000000Yx", DatatypeError.InvalidCharacter, 20)]
    [Arguments("P1Y100000000000000000", DatatypeError.InvalidLexicalForm, 21)]
    public async Task Parse_Failure_ReportsTheErrorAtTheOffsetOfTheOriginalForm(
        string lexical,
        DatatypeError error,
        int offset
    )
    {
        var result = XsdBigDuration.Parse(lexical.AsSpan());

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(error);
        await Assert.That(result.ErrorOffset).IsEqualTo(offset);
    }

    [Test]
    public async Task Parse_Kind_IsHonoredForBigMonths()
    {
        await Assert
            .That(Big("P100000000000000000M", DurationKind.YearMonth).ToString())
            .IsEqualTo("P8333333333333333Y4M");
        await Assert
            .That(XsdBigDuration.Parse("P100000000000000000YT1H".AsSpan(), DurationKind.YearMonth).Success)
            .IsFalse();
        await Assert
            .That(XsdBigDuration.Parse("P100000000000000000Y".AsSpan(), DurationKind.DayTime).Success)
            .IsFalse();
    }

    [Test]
    public async Task ToString_Zero_UsesTheKindForTheSpelling()
    {
        await Assert.That(Big("P0M", DurationKind.YearMonth).ToString(DurationKind.YearMonth)).IsEqualTo("P0M");
        await Assert.That(Big("PT0S").ToString()).IsEqualTo("PT0S");
    }

    [Test]
    public async Task Equality_EqualMonthsAndSeconds_AreEqualWithEqualHashCodes()
    {
        var a = Big("P100000000000000000Y");
        var b = Big("P1200000000000000000M");
        var c = Big("P100000000000000001Y");
        var d = Big("P100000000000000000YT1S");

        await Assert.That(a == b).IsTrue();
        await Assert.That(a.Equals((object)b)).IsTrue();
        await Assert.That(a.GetHashCode()).IsEqualTo(b.GetHashCode());
        await Assert.That(a != c).IsTrue();
        await Assert.That(a != d).IsTrue();
        await Assert.That(a.Equals(new object())).IsFalse();
    }
}
