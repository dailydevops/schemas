namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Numeric;

using System.Globalization;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Ordered;
using NetEvolve.Schemas.Xml.Datatypes.Numeric;

/// <summary>Characterization of <see cref="XsdInteger"/> against <see cref="BigInteger"/> across the long boundary.</summary>
public class XsdIntegerRepresentationTests
{
    private static readonly BigInteger[] Values =
    [
        BigInteger.Zero,
        BigInteger.One,
        BigInteger.MinusOne,
        7,
        -7,
        int.MinValue,
        int.MaxValue,
        (BigInteger)int.MaxValue + 1,
        (BigInteger)int.MinValue - 1,
        uint.MaxValue,
        (BigInteger)uint.MaxValue + 1,
        long.MinValue,
        long.MaxValue,
        (BigInteger)long.MaxValue + 1,
        (BigInteger)long.MinValue - 1,
        (BigInteger)long.MaxValue - 1,
        (BigInteger)long.MinValue + 1,
        ulong.MaxValue,
        (BigInteger)ulong.MaxValue + 1,
        BigInteger.Pow(10, 18),
        BigInteger.Pow(10, 18) - 1,
        BigInteger.Pow(10, 19),
        -BigInteger.Pow(10, 19),
        BigInteger.Pow(10, 40),
        -BigInteger.Pow(10, 40) - 3,
    ];

    private static string Text(BigInteger v) => v.ToString(CultureInfo.InvariantCulture);

    private static IDatatypeDescriptor<XsdInteger> Integer(string name) =>
        (IDatatypeDescriptor<XsdInteger>)BuiltInDatatypes.For(XsdVersion.V11).Get(name);

    [Test]
    public async Task Value_ToString_RoundTripsEveryBoundaryValue()
    {
        foreach (var v in Values)
        {
            var x = new XsdInteger(v);
            await Assert.That(x.Value).IsEqualTo(v);
            await Assert.That(x.ToString()).IsEqualTo(Text(v));
            await Assert.That(XsdNumeric.ToCanonicalString(x)).IsEqualTo(Text(v));
        }
    }

    [Test]
    public async Task Parse_EveryBoundaryValue_EqualsConstructedValueWithEqualHash()
    {
        var integer = Integer("integer");
        foreach (var v in Values)
        {
            foreach (
                var lexical in new[]
                {
                    Text(v),
                    (v.Sign < 0 ? "-" : "+") + "000" + BigInteger.Abs(v).ToString(CultureInfo.InvariantCulture),
                }
            )
            {
                var parsed = integer.Parse(lexical);
                await Assert.That(parsed.Success).IsTrue();
                var built = new XsdInteger(v);
                await Assert.That(parsed.Value).IsEqualTo(built);
                await Assert.That(parsed.Value == built).IsTrue();
                await Assert.That(parsed.Value.GetHashCode()).IsEqualTo(built.GetHashCode());
                await Assert.That(parsed.Value.Value).IsEqualTo(v);
                await Assert.That(parsed.Value.Equals((object)built)).IsTrue();
            }
        }
    }

    [Test]
    public async Task EqualsCompareToAndOperators_AllPairs_MatchBigInteger()
    {
        foreach (var a in Values)
        {
            foreach (var b in Values)
            {
                var x = new XsdInteger(a);
                var y = new XsdInteger(b);
                var expected = a.CompareTo(b);
                await Assert.That(Math.Sign(x.CompareTo(y))).IsEqualTo(expected);
                await Assert.That(x.Equals(y)).IsEqualTo(expected == 0);
                await Assert.That(x == y).IsEqualTo(expected == 0);
                await Assert.That(x != y).IsEqualTo(expected != 0);
                await Assert.That(x < y).IsEqualTo(expected < 0);
                await Assert.That(x <= y).IsEqualTo(expected <= 0);
                await Assert.That(x > y).IsEqualTo(expected > 0);
                await Assert.That(x >= y).IsEqualTo(expected >= 0);
                if (expected == 0)
                {
                    await Assert.That(x.GetHashCode()).IsEqualTo(y.GetHashCode());
                }
            }
        }
    }

    [Test]
    public async Task Default_EqualsZero()
    {
        var zero = new XsdInteger(BigInteger.Zero);
        await Assert.That(default(XsdInteger)).IsEqualTo(zero);
        await Assert.That(default(XsdInteger).GetHashCode()).IsEqualTo(zero.GetHashCode());
        await Assert.That(default(XsdInteger).ToString()).IsEqualTo("0");
        await Assert.That(default(XsdInteger).Value).IsEqualTo(BigInteger.Zero);
        await Assert.That(Integer("integer").Parse("-0").Value).IsEqualTo(zero);
    }

    [Test]
    public async Task Equals_Object_RejectsOtherTypes()
    {
        await Assert.That(new XsdInteger(5).Equals((object)5)).IsFalse();
        await Assert.That(new XsdInteger(5).Equals(null)).IsFalse();
    }

    [Test]
    public async Task XsdValue_RoundTrip_EveryBoundaryValue()
    {
        foreach (var v in Values)
        {
            var x = new XsdInteger(v);
            var value = XsdValue.From(x);
            await Assert.That(value.Kind).IsEqualTo(XsdValueKind.Integer);
            await Assert.That(value.TryGetInteger(out var back)).IsTrue();
            await Assert.That(back).IsEqualTo(x);
            await Assert.That(back.Value).IsEqualTo(v);
        }

        await Assert.That(XsdValue.From(1.5).TryGetInteger(out var none)).IsFalse();
        await Assert.That(none).IsEqualTo(default(XsdInteger));
    }

    [Test]
    [Arguments("long", "-9223372036854775808", "9223372036854775807")]
    [Arguments("int", "-2147483648", "2147483647")]
    [Arguments("short", "-32768", "32767")]
    [Arguments("byte", "-128", "127")]
    [Arguments("unsignedLong", "0", "18446744073709551615")]
    [Arguments("unsignedInt", "0", "4294967295")]
    [Arguments("unsignedShort", "0", "65535")]
    [Arguments("unsignedByte", "0", "255")]
    [Arguments("nonNegativeInteger", "0", "")]
    [Arguments("positiveInteger", "1", "")]
    [Arguments("nonPositiveInteger", "", "0")]
    [Arguments("negativeInteger", "", "-1")]
    [Arguments("integer", "", "")]
    public async Task DerivedType_AcceptsExactlyItsRange_AtAndBeyondEdges(string name, string min, string max)
    {
        var descriptor = Integer(name);
        BigInteger? lower = string.IsNullOrEmpty(min) ? null : BigInteger.Parse(min, CultureInfo.InvariantCulture);
        BigInteger? upper = string.IsNullOrEmpty(max) ? null : BigInteger.Parse(max, CultureInfo.InvariantCulture);
        var edges = new[] { lower, upper }.Where(e => e is not null).Select(e => e!.Value).ToArray();
        foreach (var v in Values.Concat(edges).Concat(edges.Select(e => e - 1)).Concat(edges.Select(e => e + 1)))
        {
            var expected = (lower is null || v >= lower) && (upper is null || v <= upper);
            var result = descriptor.Parse(Text(v));
            await Assert.That(result.Success).IsEqualTo(expected);
            if (expected)
            {
                await Assert.That(result.Value.Value).IsEqualTo(v);
            }
        }
    }

    [Test]
    [Arguments(1, "9", true)]
    [Arguments(1, "10", false)]
    [Arguments(19, "-9223372036854775808", true)]
    [Arguments(18, "-9223372036854775808", false)]
    [Arguments(19, "9223372036854775807", true)]
    [Arguments(20, "18446744073709551615", true)]
    [Arguments(19, "18446744073709551615", false)]
    [Arguments(1, "0", true)]
    [Arguments(40, "10000000000000000000000000000000000000000", false)]
    [Arguments(41, "10000000000000000000000000000000000000000", true)]
    public async Task TotalDigitsFacet_CountsDigitsAcrossTheLongBoundary(int limit, string lexical, bool expected)
    {
        var value = Integer("integer").Parse(lexical).Value;
        await Assert.That(new TotalDigitsFacet(limit).IsSatisfiedBy(value)).IsEqualTo(expected);
    }

    [Test]
    public async Task IntegerBound_Satisfaction_MatchesBigIntegerForSmallAndBigBounds()
    {
        foreach (var bound in Values)
        {
            foreach (var kind in new[] { FacetKind.MinInclusive, FacetKind.MaxInclusive })
            {
                var facet = ConstructBound(kind, bound);
                await Assert.That(facet.Value).IsEqualTo(new XsdInteger(bound));
                foreach (var v in Values)
                {
                    var expected = kind == FacetKind.MinInclusive ? v >= bound : v <= bound;
                    await Assert.That(facet.IsSatisfiedBy(new XsdInteger(v))).IsEqualTo(expected);
                }
            }
        }
    }

    [Test]
    [Arguments("int", "-2147483649", FacetKind.MinInclusive)]
    [Arguments("int", "2147483648", FacetKind.MaxInclusive)]
    [Arguments("int", "-99999999999999999999", FacetKind.MinInclusive)]
    [Arguments("int", "99999999999999999999", FacetKind.MaxInclusive)]
    [Arguments("long", "-9223372036854775809", FacetKind.MinInclusive)]
    [Arguments("long", "9223372036854775808", FacetKind.MaxInclusive)]
    [Arguments("byte", "-129", FacetKind.MinInclusive)]
    [Arguments("byte", "128", FacetKind.MaxInclusive)]
    [Arguments("unsignedLong", "-1", FacetKind.MinInclusive)]
    [Arguments("unsignedLong", "18446744073709551616", FacetKind.MaxInclusive)]
    [Arguments("unsignedByte", "-1", FacetKind.MinInclusive)]
    [Arguments("unsignedByte", "256", FacetKind.MaxInclusive)]
    [Arguments("positiveInteger", "0", FacetKind.MinInclusive)]
    [Arguments("negativeInteger", "0", FacetKind.MaxInclusive)]
    [Arguments("nonNegativeInteger", "-1", FacetKind.MinInclusive)]
    [Arguments("nonPositiveInteger", "1", FacetKind.MaxInclusive)]
    public async Task DerivedType_ReportsTheViolatedBoundKind(string name, string lexical, FacetKind expected)
    {
        var result = Integer(name).Validate(lexical.AsSpan());
        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.FailedFacet).IsEqualTo(expected);
    }

    [Test]
    [Arguments("100", 3, true)]
    [Arguments("100", 2, false)]
    [Arguments("-1000000000000000000", 19, true)]
    [Arguments("-1000000000000000000", 18, false)]
    [Arguments("-0", 1, true)]
    [Arguments("+00012", 2, true)]
    [Arguments("+00012", 1, false)]
    public async Task TotalDigitsFacet_CountsTrailingZerosAndIgnoresSignAndLeadingZeros(
        string lexical,
        int limit,
        bool expected
    )
    {
        var value = Integer("integer").Parse(lexical).Value;
        await Assert.That(new TotalDigitsFacet(limit).IsSatisfiedBy(value)).IsEqualTo(expected);
    }

    [Test]
    public async Task TryPair_ReturnsNull_ForSameKindOrForeignFacet()
    {
        IPairableBound<XsdInteger> min = new IntegerBound(FacetKind.MinInclusive, 0);

        await Assert.That(min.TryPair(new IntegerBound(FacetKind.MinInclusive, 1))).IsNull();
        await Assert.That(min.TryPair(new TotalDigitsFacet(3))).IsNull();
    }

    [Test]
    [Arguments(0L, 10L, "5", true, FacetKind.MinInclusive)]
    [Arguments(0L, 10L, "-1", false, FacetKind.MinInclusive)]
    [Arguments(0L, 10L, "11", false, FacetKind.MaxInclusive)]
    [Arguments(0L, 10L, "99999999999999999999", false, FacetKind.MaxInclusive)]
    [Arguments(0L, 10L, "-99999999999999999999", false, FacetKind.MinInclusive)]
    public async Task IntegerRange_WithinLong_ChecksBothBounds(
        long min,
        long max,
        string lexical,
        bool valid,
        FacetKind failed
    )
    {
        var value = new XsdInteger(BigInteger.Parse(lexical, CultureInfo.InvariantCulture));
        var fused =
            (IFusedFacet<XsdInteger>)
                ((IPairableBound<XsdInteger>)new IntegerBound(FacetKind.MinInclusive, min)).TryPair(
                    new IntegerBound(FacetKind.MaxInclusive, max)
                )!;

        await Assert.That(fused.IsSatisfiedBy(value)).IsEqualTo(valid);
        if (!valid)
        {
            await Assert.That(fused.FailedKind(value)).IsEqualTo(failed);
        }
    }

    [Test]
    [Arguments("0", "18446744073709551615", "5", true)]
    [Arguments("0", "18446744073709551615", "18446744073709551616", false)]
    [Arguments("0", "18446744073709551615", "-1", false)]
    [Arguments("-18446744073709551616", "0", "-5", true)]
    [Arguments("-18446744073709551616", "0", "1", false)]
    [Arguments("-18446744073709551616", "18446744073709551616", "9223372036854775807", true)]
    [Arguments("18446744073709551616", "36893488147419103232", "5", false)]
    [Arguments("-36893488147419103232", "-18446744073709551616", "5", false)]
    public async Task IntegerRange_BeyondLong_FallsBackToBigIntegerComparison(
        string min,
        string max,
        string lexical,
        bool valid
    )
    {
        var value = new XsdInteger(BigInteger.Parse(lexical, CultureInfo.InvariantCulture));
        var fused =
            (IFusedFacet<XsdInteger>)
                (
                    (IPairableBound<XsdInteger>)
                        new IntegerBound(FacetKind.MinInclusive, BigInteger.Parse(min, CultureInfo.InvariantCulture))
                ).TryPair(
                    new IntegerBound(FacetKind.MaxInclusive, BigInteger.Parse(max, CultureInfo.InvariantCulture))
                )!;

        await Assert.That(fused.IsSatisfiedBy(value)).IsEqualTo(valid);
    }

    [Test]
    [Arguments(FacetKind.MinInclusive, 0L, 10L, "5", true, FacetKind.MinInclusive)]
    [Arguments(FacetKind.MinInclusive, 0L, 10L, "-1", false, FacetKind.MinInclusive)]
    [Arguments(FacetKind.MinInclusive, 0L, 10L, "11", false, FacetKind.MaxInclusive)]
    [Arguments(FacetKind.MaxInclusive, 0L, 10L, "5", true, FacetKind.MaxInclusive)]
    [Arguments(FacetKind.MaxInclusive, 0L, 10L, "-1", false, FacetKind.MinInclusive)]
    [Arguments(FacetKind.MaxInclusive, 0L, 10L, "11", false, FacetKind.MaxInclusive)]
    [Arguments(FacetKind.MaxInclusive, 0L, 10L, "99999999999999999999", false, FacetKind.MaxInclusive)]
    public async Task IntegerRange_PairedInEitherOrder_ChecksBothBoundsAndReportsTheFailedKind(
        FacetKind firstKind,
        long min,
        long max,
        string lexical,
        bool valid,
        FacetKind failed
    )
    {
        var value = new XsdInteger(BigInteger.Parse(lexical, CultureInfo.InvariantCulture));
        var minBound = new IntegerBound(FacetKind.MinInclusive, min);
        var maxBound = new IntegerBound(FacetKind.MaxInclusive, max);
        var (first, second) = firstKind == FacetKind.MinInclusive ? (minBound, maxBound) : (maxBound, minBound);
        var fused = (IFusedFacet<XsdInteger>)((IPairableBound<XsdInteger>)first).TryPair(second)!;

        await Assert.That(fused.Kind).IsEqualTo(firstKind);
        await Assert.That(fused.IsSatisfiedBy(value)).IsEqualTo(valid);
        if (!valid)
        {
            await Assert.That(fused.FailedKind(value)).IsEqualTo(failed);
        }
    }

    [Test]
    [Arguments(FacetKind.MinInclusive, 5, FacetKind.MinInclusive, 5, true)]
    [Arguments(FacetKind.MinInclusive, 5, FacetKind.MinInclusive, 9, true)]
    [Arguments(FacetKind.MinInclusive, 5, FacetKind.MinInclusive, 1, false)]
    [Arguments(FacetKind.MaxInclusive, 5, FacetKind.MaxInclusive, 5, true)]
    [Arguments(FacetKind.MaxInclusive, 5, FacetKind.MaxInclusive, 1, true)]
    [Arguments(FacetKind.MaxInclusive, 5, FacetKind.MaxInclusive, 9, false)]
    [Arguments(FacetKind.MinInclusive, 5, FacetKind.MaxInclusive, 9, false)]
    [Arguments(FacetKind.MaxInclusive, 5, FacetKind.MinInclusive, 1, false)]
    public async Task IsImpliedBy_RequiresTheSameKindAndATighterBound(
        FacetKind kind,
        int bound,
        FacetKind otherKind,
        int otherBound,
        bool expected
    )
    {
        IFoldableBound<XsdInteger> facet = new IntegerBound(kind, bound);

        await Assert.That(facet.IsImpliedBy(new IntegerBound(otherKind, otherBound))).IsEqualTo(expected);
        await Assert.That(facet.IsImpliedBy(new TotalDigitsFacet(3))).IsFalse();
    }

    [Test]
    [Arguments(FacetKind.MinInclusive, "-9223372036854775808", "-9223372036854775808", true)]
    [Arguments(FacetKind.MinInclusive, "-9223372036854775809", "-9223372036854775808", true)]
    [Arguments(FacetKind.MinInclusive, "-9223372036854775809", "9223372036854775807", true)]
    [Arguments(FacetKind.MinInclusive, "9223372036854775808", "9223372036854775807", false)]
    [Arguments(FacetKind.MinInclusive, "9223372036854775807", "9223372036854775808", true)]
    [Arguments(FacetKind.MaxInclusive, "9223372036854775807", "9223372036854775807", true)]
    [Arguments(FacetKind.MaxInclusive, "9223372036854775808", "-9223372036854775808", true)]
    [Arguments(FacetKind.MaxInclusive, "-9223372036854775809", "-9223372036854775808", false)]
    [Arguments(FacetKind.MaxInclusive, "9223372036854775807", "-9223372036854775809", true)]
    public async Task IntegerBound_AtTheLongEdges_DecidesBySignOrComparison(
        FacetKind kind,
        string bound,
        string lexical,
        bool expected
    )
    {
        var facet = new IntegerBound(kind, BigInteger.Parse(bound, CultureInfo.InvariantCulture));
        var value = new XsdInteger(BigInteger.Parse(lexical, CultureInfo.InvariantCulture));

        await Assert.That(facet.IsSatisfiedBy(value)).IsEqualTo(expected);
    }

    private static IntegerBound ConstructBound(FacetKind kind, BigInteger bound) => new(kind, bound);
}
