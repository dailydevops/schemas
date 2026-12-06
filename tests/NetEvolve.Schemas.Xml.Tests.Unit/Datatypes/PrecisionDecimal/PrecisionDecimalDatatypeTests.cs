namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.PrecisionDecimal;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Ordered;
using NetEvolve.Schemas.Xml.Datatypes.PrecisionDecimal;

public class PrecisionDecimalDatatypeTests
{
    private static IDatatypeDescriptor<XsdPrecisionDecimal> Type =>
        (IDatatypeDescriptor<XsdPrecisionDecimal>)BuiltInDatatypes.For(XsdVersion.V11).Get("precisionDecimal");

    private static XsdPrecisionDecimal P(string lexical) => XsdPrecisionDecimal.Parse(lexical).Value;

    [Test]
    public async Task Registry_Version10_DoesNotHaveTheType() =>
        await Assert.That(BuiltInDatatypes.For(XsdVersion.V10).TryGet("precisionDecimal", out _)).IsFalse();

    [Test]
    public async Task Registry_Version11_HasTheType() =>
        await Assert.That(BuiltInDatatypes.For(XsdVersion.V11).TryGet("precisionDecimal", out _)).IsTrue();

    [Test]
    [Arguments("0", true)]
    [Arguments("-0.00", true)]
    [Arguments("+1.5e3", true)]
    [Arguments(".5", true)]
    [Arguments("5.", true)]
    [Arguments("1E-2", true)]
    [Arguments("INF", true)]
    [Arguments("+INF", true)]
    [Arguments("-INF", true)]
    [Arguments("NaN", true)]
    [Arguments("  12.50  ", true)]
    [Arguments("", false)]
    [Arguments(".", false)]
    [Arguments("e5", false)]
    [Arguments("1e", false)]
    [Arguments("1e+", false)]
    [Arguments("1.2.3", false)]
    [Arguments("+NaN", false)]
    [Arguments("-NaN", false)]
    [Arguments("inf", false)]
    [Arguments("nan", false)]
    [Arguments("Infinity", false)]
    [Arguments("0x10", false)]
    [Arguments("1 2", false)]
    public async Task Validate_LexicalSpace(string lexical, bool valid) =>
        await Assert.That(Type.Validate(lexical).IsValid).IsEqualTo(valid);

    [Test]
    [Arguments("300", 300, 0)]
    [Arguments("3.00", 300, 2)]
    [Arguments("3.0e2", 30, -1)]
    [Arguments("3.00e2", 300, 0)]
    [Arguments("0.00", 0, 2)]
    [Arguments("-12.5E1", -125, 0)]
    [Arguments("1e3", 1, -3)]
    [Arguments("0.0100", 100, 4)]
    public async Task Parse_KeepsCoefficientAndScale(string lexical, int coefficient, int scale)
    {
        var value = P(lexical);

        await Assert.That(value.Coefficient).IsEqualTo(new System.Numerics.BigInteger(coefficient));
        await Assert.That(value.Scale).IsEqualTo(scale);
    }

    [Test]
    public async Task Parse_NegativeZero_KeepsTheSign()
    {
        await Assert.That(P("-0").IsNegative).IsTrue();
        await Assert.That(P("0").IsNegative).IsFalse();
        await Assert.That(P("-0").IsZero).IsTrue();
    }

    [Test]
    public async Task Parse_ExponentBeyondScaleRange_IsOverflow()
    {
        var result = XsdPrecisionDecimal.Parse("1e99999999999");

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(DatatypeError.Overflow);
    }

    [Test]
    public async Task Parse_TooManyDigits_IsDigitCap()
    {
        var result = XsdPrecisionDecimal.Parse(new string('1', XsdPrecisionDecimal.DefaultMaxDigits + 1));

        await Assert.That(result.Error).IsEqualTo(DatatypeError.DigitCap);
    }

    [Test]
    [Arguments("1.0", "1.00", XsdOrder.Equal)]
    [Arguments("0", "-0", XsdOrder.Equal)]
    [Arguments("1e2", "100", XsdOrder.Equal)]
    [Arguments("1", "2", XsdOrder.Less)]
    [Arguments("-2", "-1", XsdOrder.Less)]
    [Arguments("-1", "1", XsdOrder.Less)]
    [Arguments("0.001", "0.01", XsdOrder.Less)]
    [Arguments("12", "1.3e1", XsdOrder.Less)]
    [Arguments("1e1000000", "1", XsdOrder.Greater)]
    [Arguments("-1e1000000", "-1", XsdOrder.Less)]
    [Arguments("1e-1000000", "0", XsdOrder.Greater)]
    [Arguments("INF", "1e1000000", XsdOrder.Greater)]
    [Arguments("-INF", "-1e1000000", XsdOrder.Less)]
    [Arguments("INF", "INF", XsdOrder.Equal)]
    [Arguments("-INF", "INF", XsdOrder.Less)]
    [Arguments("NaN", "NaN", XsdOrder.Incomparable)]
    [Arguments("NaN", "1", XsdOrder.Incomparable)]
    [Arguments("INF", "NaN", XsdOrder.Incomparable)]
    public async Task Compare_FollowsTheValueSpaceOrder(string a, string b, XsdOrder expected)
    {
        var left = P(a);
        var right = P(b);

        await Assert.That(Type.Compare(in left, in right)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("1.0", "1.0", true)]
    [Arguments("1.0", "1.00", false)]
    [Arguments("0", "-0", false)]
    [Arguments("NaN", "NaN", true)]
    [Arguments("INF", "INF", true)]
    [Arguments("INF", "-INF", false)]
    [Arguments("1e2", "100", false)]
    public async Task IsIdentical_NeedsSameNumberScaleAndSign(string a, string b, bool expected)
    {
        var left = P(a);
        var right = P(b);

        await Assert.That(Type.IsIdentical(in left, in right)).IsEqualTo(expected);
        await Assert.That(left.Equals(right)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("0", "0")]
    [Arguments("-0.00", "-0.00")]
    [Arguments("300", "300")]
    [Arguments("3.00", "3.00")]
    [Arguments("0.5", "0.5")]
    [Arguments("0.0001", "0.0001")]
    [Arguments("12.50", "12.50")]
    [Arguments("3.0e2", "3.0E2")]
    [Arguments("1e3", "1E3")]
    [Arguments("12345678", "1.2345678E7")]
    [Arguments("0.0000001", "1E-7")]
    [Arguments("-1.5E-9", "-1.5E-9")]
    [Arguments("INF", "INF")]
    [Arguments("+INF", "INF")]
    [Arguments("-INF", "-INF")]
    [Arguments("NaN", "NaN")]
    public async Task ToString_IsTheCanonicalFormAndRoundTrips(string lexical, string canonical)
    {
        var value = P(lexical);

        await Assert.That(value.ToString()).IsEqualTo(canonical);
        await Assert.That(P(canonical).Equals(value)).IsTrue();
    }

    [Test]
    [Arguments("100", 3)]
    [Arguments("3.0e2", 2)]
    [Arguments("0.0120", 3)]
    [Arguments("0", 1)]
    public async Task Precision_CountsTheCoefficientDigits(string lexical, int digits) =>
        await Assert.That(P(lexical).Precision).IsEqualTo(digits);

    [Test]
    [Arguments("123.45", 5, true)]
    [Arguments("123.45", 4, false)]
    [Arguments("1.50", 3, true)]
    [Arguments("1.50", 2, false)]
    [Arguments("0.000", 1, true)]
    [Arguments("INF", 1, true)]
    [Arguments("NaN", 1, true)]
    public async Task TotalDigitsFacet_CountsCoefficientDigits(string lexical, int total, bool expected)
    {
        var value = P(lexical);

        await Assert.That(new TotalDigitsFacet(total).IsSatisfiedBy(in value)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("1.25", 2, true)]
    [Arguments("1.250", 2, false)]
    [Arguments("300", 0, true)]
    [Arguments("3.0e2", -1, true)]
    [Arguments("300", -1, false)]
    [Arguments("INF", -5, true)]
    [Arguments("NaN", -5, true)]
    public async Task MaxScaleFacet_BoundsTheScale(string lexical, int max, bool expected)
    {
        var value = P(lexical);

        await Assert.That(new MaxScaleFacet(max).IsSatisfiedBy(in value)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("1.25", 2, true)]
    [Arguments("1.2", 2, false)]
    [Arguments("5", 0, true)]
    [Arguments("5", 1, false)]
    [Arguments("3e2", -2, true)]
    [Arguments("INF", 9, true)]
    [Arguments("NaN", 9, true)]
    public async Task MinScaleFacet_BoundsTheScale(string lexical, int min, bool expected)
    {
        var value = P(lexical);

        await Assert.That(new MinScaleFacet(min).IsSatisfiedBy(in value)).IsEqualTo(expected);
    }

    [Test]
    public async Task BoundFacet_NaNValueAndNaNBound_NeverSatisfyAnyBound()
    {
        var nan = P("NaN");
        var one = P("1");

        await Assert
            .That(new BoundFacet<XsdPrecisionDecimal>(FacetKind.MinInclusive, Type, one).IsSatisfiedBy(in nan))
            .IsFalse();
        await Assert
            .That(new BoundFacet<XsdPrecisionDecimal>(FacetKind.MaxInclusive, Type, nan).IsSatisfiedBy(in one))
            .IsFalse();
        await Assert
            .That(new BoundFacet<XsdPrecisionDecimal>(FacetKind.MaxInclusive, Type, nan).IsSatisfiedBy(in nan))
            .IsFalse();
    }

    [Test]
    public async Task Derive_WithFacets_ValidatesTheValueSpace()
    {
        var derived = new AtomicDescriptor<XsdPrecisionDecimal>(
            "price",
            (AtomicDescriptor<XsdPrecisionDecimal>)Type,
            null,
            [
                new TotalDigitsFacet(5),
                new MaxScaleFacet(2),
                new MinScaleFacet(2),
                new BoundFacet<XsdPrecisionDecimal>(FacetKind.MaxInclusive, Type, P("99.99")),
            ]
        );

        await Assert.That(derived.Validate("12.50").IsValid).IsTrue();
        await Assert.That(derived.Validate("12.5").IsValid).IsFalse();
        await Assert.That(derived.Validate("12.500").IsValid).IsFalse();
        await Assert.That(derived.Validate("100.00").IsValid).IsFalse();
        await Assert.That(derived.Validate("NaN").IsValid).IsFalse();
        await Assert.That(derived.Validate("INF").IsValid).IsFalse();
    }

    [Test]
    [Arguments(FacetKind.TotalDigits, true)]
    [Arguments(FacetKind.MaxScale, true)]
    [Arguments(FacetKind.MinScale, true)]
    [Arguments(FacetKind.MaxInclusive, true)]
    [Arguments(FacetKind.Enumeration, true)]
    [Arguments(FacetKind.Pattern, true)]
    [Arguments(FacetKind.WhiteSpace, true)]
    [Arguments(FacetKind.FractionDigits, false)]
    [Arguments(FacetKind.Length, false)]
    public async Task Applicability_PrecisionDecimal(FacetKind facet, bool expected) =>
        await Assert
            .That(
                FacetApplicability.IsApplicable(
                    facet,
                    DatatypeVariety.Atomic,
                    PrimitiveKind.PrecisionDecimal,
                    XsdVersion.V11
                )
            )
            .IsEqualTo(expected);

    [Test]
    [Arguments(PrimitiveKind.DecimalType)]
    [Arguments(PrimitiveKind.DoubleType)]
    [Arguments(PrimitiveKind.StringType)]
    public async Task Applicability_ScaleFacets_OnlyApplyToPrecisionDecimal(PrimitiveKind primitive)
    {
        await Assert
            .That(
                FacetApplicability.IsApplicable(FacetKind.MaxScale, DatatypeVariety.Atomic, primitive, XsdVersion.V11)
            )
            .IsFalse();
        await Assert
            .That(
                FacetApplicability.IsApplicable(FacetKind.MinScale, DatatypeVariety.Atomic, primitive, XsdVersion.V11)
            )
            .IsFalse();
    }

    [Test]
    public async Task Applicability_ScaleFacets_AreNotApplicableInVersion10() =>
        await Assert
            .That(
                FacetApplicability.IsApplicable(
                    FacetKind.MaxScale,
                    DatatypeVariety.Atomic,
                    PrimitiveKind.PrecisionDecimal,
                    XsdVersion.V10
                )
            )
            .IsFalse();

    [Test]
    public async Task Restriction_ScaleFacets_CannotBeLoosened()
    {
        var type = Type;
        var baseSet = new OrderedFacetSet<XsdPrecisionDecimal>(maxScale: 4, minScale: 1);

        var looserMax = OrderedFacetRestriction.Validate(
            type,
            PrimitiveKind.PrecisionDecimal,
            baseSet,
            new(maxScale: 5)
        );
        var looserMin = OrderedFacetRestriction.Validate(
            type,
            PrimitiveKind.PrecisionDecimal,
            baseSet,
            new(minScale: 0)
        );
        var crossed = OrderedFacetRestriction.Validate(type, PrimitiveKind.PrecisionDecimal, baseSet, new(maxScale: 0));
        var tighter = OrderedFacetRestriction.Validate(
            type,
            PrimitiveKind.PrecisionDecimal,
            baseSet,
            new(maxScale: 3, minScale: 2)
        );

        await Assert.That(looserMax.Error).IsEqualTo(OrderedFacetRestrictionError.MaxScaleLoosened);
        await Assert.That(looserMin.Error).IsEqualTo(OrderedFacetRestrictionError.MinScaleLoosened);
        await Assert.That(crossed.Error).IsEqualTo(OrderedFacetRestrictionError.MinScaleGreaterThanMaxScale);
        await Assert.That(tighter.IsValid).IsTrue();
    }

    [Test]
    public async Task Restriction_ScaleFacets_FixedFlagBlocksAChange()
    {
        var baseSet = new OrderedFacetSet<XsdPrecisionDecimal>(
            maxScale: 4,
            fixedFacets: default(FacetKindSet).With(FacetKind.MaxScale)
        );

        var result = OrderedFacetRestriction.Validate(Type, PrimitiveKind.PrecisionDecimal, baseSet, new(maxScale: 3));

        await Assert.That(result.Error).IsEqualTo(OrderedFacetRestrictionError.FixedFacetChanged);
    }
}
