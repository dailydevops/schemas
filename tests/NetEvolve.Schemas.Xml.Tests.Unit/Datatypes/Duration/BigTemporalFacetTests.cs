namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Duration;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Ordered;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Pattern;

/// <summary>The enumeration, pattern, and explicitTimezone facets and the partial order over the big duration and dateTime descriptors (#2434).</summary>
public class BigTemporalFacetTests
{
    private static AtomicDescriptor<XsdBigDuration> DurationEnum(params string[] values)
    {
        var type = BigTemporalDatatypes.Duration(XsdVersion.V11);
        var list = new XsdBigDuration[values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            list[i] = type.Parse(values[i].AsSpan()).Value;
        }

        return new AtomicDescriptor<XsdBigDuration>(
            "r",
            type,
            null,
            [new EnumerationFacet<XsdBigDuration>(type, list)]
        );
    }

    private static AtomicDescriptor<XsdBigDateTime> DateTimeEnum(params string[] values)
    {
        var type = BigTemporalDatatypes.DateTime(XsdDateTimeKind.DateTime, XsdVersion.V11);
        var list = new XsdBigDateTime[values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            list[i] = type.Parse(values[i].AsSpan()).Value;
        }

        return new AtomicDescriptor<XsdBigDateTime>(
            "r",
            type,
            null,
            [new EnumerationFacet<XsdBigDateTime>(type, list)]
        );
    }

    [Test]
    [Arguments("P100000000000000000M", true)]
    [Arguments("P100000000000000001M", false)]
    [Arguments("P8333333333333333Y4M", true)]
    [Arguments("P1M", false)]
    public async Task Duration_Enumeration_ComparesBeyondTheCap(string value, bool valid)
    {
        var type = DurationEnum("P100000000000000000M", "-P100000000000000000M");

        await Assert.That(type.Validate(value.AsSpan()).IsValid).IsEqualTo(valid);
    }

    [Test]
    public async Task Duration_Enumeration_EqualValuesInDifferentLexicalForms_Match()
    {
        var type = DurationEnum("P1Y");

        await Assert.That(type.Validate("P12M".AsSpan()).IsValid).IsTrue();
    }

    [Test]
    public async Task Duration_Enumeration_IncomparableValuesDoNotMatch()
    {
        var type = DurationEnum("P1M");

        await Assert.That(type.Validate("P30D".AsSpan()).IsValid).IsFalse();
        await Assert.That(type.Validate("P1M".AsSpan()).IsValid).IsTrue();
    }

    [Test]
    [Arguments("P0M", "PT0S", true)]
    [Arguments("-P0M", "PT0S", true)]
    [Arguments("PT86400S", "P1D", true)]
    public async Task Duration_Enumeration_EqualityFollowsTheValueSpace(string listed, string value, bool valid)
    {
        var type = DurationEnum(listed);

        await Assert.That(type.Validate(value.AsSpan()).IsValid).IsEqualTo(valid);
    }

    [Test]
    [Arguments("100000000000000000-01-01T00:00:00Z", true)]
    [Arguments("100000000000000000-01-01T01:00:00+01:00", true)]
    [Arguments("100000000000000000-01-01T00:00:01Z", false)]
    [Arguments("100000000000000001-01-01T00:00:00Z", false)]
    public async Task DateTime_Enumeration_ComparesInstantsBeyondTheCap(string value, bool valid)
    {
        var type = DateTimeEnum("100000000000000000-01-01T00:00:00Z");

        await Assert.That(type.Validate(value.AsSpan()).IsValid).IsEqualTo(valid);
    }

    [Test]
    public async Task DateTime_Enumeration_TimezonelessValueIsIncomparableWithinFourteenHours()
    {
        var type = DateTimeEnum("100000000000000000-01-01T12:00:00Z");

        await Assert.That(type.Validate("100000000000000000-01-01T12:00:00".AsSpan()).IsValid).IsFalse();
    }

    [Test]
    public async Task DateTime_Enumeration_MidnightAndEndOfDayAreTheSameInstant()
    {
        var type = DateTimeEnum("100000000000000001-01-01T00:00:00Z");

        await Assert.That(type.Validate("100000000000000000-12-31T24:00:00Z".AsSpan()).IsValid).IsTrue();
    }

    [Test]
    [Arguments(
        FacetKind.MaxInclusive,
        "100000000000000000-01-01T00:00:00Z",
        "99999999999999999-12-31T23:59:59.999Z",
        true
    )]
    [Arguments(
        FacetKind.MaxExclusive,
        "100000000000000000-01-01T00:00:00Z",
        "100000000000000000-01-01T00:00:00Z",
        false
    )]
    [Arguments(
        FacetKind.MinExclusive,
        "-100000000000000000-01-01T00:00:00Z",
        "-100000000000000000-01-01T00:00:00Z",
        false
    )]
    [Arguments(
        FacetKind.MinExclusive,
        "-100000000000000000-01-01T00:00:00Z",
        "-99999999999999999-01-01T00:00:00Z",
        true
    )]
    [Arguments(
        FacetKind.MaxInclusive,
        "100000000000000000-01-01T00:00:00Z",
        "100000000000000000-01-01T00:59:59-01:00",
        false
    )]
    public async Task DateTime_BoundFacet_EdgesBeyondTheCap(FacetKind kind, string bound, string value, bool valid)
    {
        var type = BigTemporalDatatypes.DateTime(XsdDateTimeKind.DateTime, XsdVersion.V11);
        var restricted = new AtomicDescriptor<XsdBigDateTime>(
            "r",
            type,
            null,
            [new BoundFacet<XsdBigDateTime>(kind, type, type.Parse(bound.AsSpan()).Value)]
        );

        await Assert.That(restricted.Validate(value.AsSpan()).IsValid).IsEqualTo(valid);
    }

    [Test]
    public async Task DateTime_TimezonelessBound_AgainstTimezoneValue_FollowsTheFourteenHourWindow()
    {
        var type = BigTemporalDatatypes.DateTime(XsdDateTimeKind.DateTime, XsdVersion.V11);
        var restricted = new AtomicDescriptor<XsdBigDateTime>(
            "r",
            type,
            null,
            [
                new BoundFacet<XsdBigDateTime>(
                    FacetKind.MinInclusive,
                    type,
                    type.Parse("100000000000000000-01-01T12:00:00".AsSpan()).Value
                ),
            ]
        );

        // More than 14 hours after the bound in every timezone: comparable and valid.
        await Assert.That(restricted.Validate("100000000000000000-01-03T00:00:00Z".AsSpan()).IsValid).IsTrue();
        // More than 14 hours before: comparable and invalid.
        await Assert.That(restricted.Validate("99999999999999999-12-31T00:00:00Z".AsSpan()).IsValid).IsFalse();
        // Inside the window: incomparable, so the bound is not satisfied.
        await Assert.That(restricted.Validate("100000000000000000-01-01T12:00:00Z".AsSpan()).IsValid).IsFalse();
    }

    [Test]
    [Arguments("P1M", "P1M", true)]
    [Arguments("P1M", "P28D", false)]
    [Arguments("P1M", "P30D", false)]
    [Arguments("P1M", "P31D", false)]
    [Arguments("P1Y", "P365D", false)]
    [Arguments("P1Y", "P366D", false)]
    public async Task Duration_BoundFacet_IncomparableValuesFailEveryBound(string bound, string value, bool valid)
    {
        var type = BigTemporalDatatypes.Duration(XsdVersion.V11);
        var parsed = type.Parse(bound.AsSpan()).Value;
        var lower = new AtomicDescriptor<XsdBigDuration>(
            "l",
            type,
            null,
            [new BoundFacet<XsdBigDuration>(FacetKind.MinInclusive, type, parsed)]
        );
        var upper = new AtomicDescriptor<XsdBigDuration>(
            "u",
            type,
            null,
            [new BoundFacet<XsdBigDuration>(FacetKind.MaxInclusive, type, parsed)]
        );

        var inRange = lower.Validate(value.AsSpan()).IsValid || upper.Validate(value.AsSpan()).IsValid;

        // P1M is not comparable with 28 to 31 days; P1Y is not comparable with 365 or 366 days.
        await Assert.That(inRange).IsEqualTo(valid);
    }

    [Test]
    [Arguments(FacetKind.MinInclusive, "P1M", "P32D", true)]
    [Arguments(FacetKind.MaxInclusive, "P1M", "P27D", true)]
    [Arguments(FacetKind.MinInclusive, "P1Y", "P366D", false)]
    [Arguments(FacetKind.MinInclusive, "P1Y", "P1Y1D", true)]
    public async Task Duration_BoundFacet_PartialOrderCases(FacetKind kind, string bound, string value, bool valid)
    {
        var type = BigTemporalDatatypes.Duration(XsdVersion.V11);
        var restricted = new AtomicDescriptor<XsdBigDuration>(
            "r",
            type,
            null,
            [new BoundFacet<XsdBigDuration>(kind, type, type.Parse(bound.AsSpan()).Value)]
        );

        await Assert.That(restricted.Validate(value.AsSpan()).IsValid).IsEqualTo(valid);
    }

    [Test]
    [Arguments("P[0-9]+M", "P100000000000000000M", true)]
    [Arguments("P[0-9]+M", "P1Y", false)]
    [Arguments("100000000000000000-.*", "100000000000000000-01", false)]
    public async Task Duration_Pattern_MatchesTheLexicalForm(string pattern, string value, bool valid)
    {
        var type = BigTemporalDatatypes.Duration(XsdVersion.V11);
        _ = PatternFacet.TryCreate([pattern], XsdVersion.V11, null, out var facet, out _);
        var restricted = new AtomicDescriptor<XsdBigDuration>("r", type, null, [facet!]);

        await Assert.That(restricted.Validate(value.AsSpan()).IsValid).IsEqualTo(valid);
    }

    [Test]
    [Arguments("1000[0-9]*-01-01T00:00:00Z", "100000000000000000-01-01T00:00:00Z", true)]
    [Arguments("1000[0-9]*-01-01T00:00:00Z", "100000000000000000-01-01T00:00:01Z", false)]
    public async Task DateTime_Pattern_MatchesTheLexicalForm(string pattern, string value, bool valid)
    {
        var type = BigTemporalDatatypes.DateTime(XsdDateTimeKind.DateTime, XsdVersion.V11);
        _ = PatternFacet.TryCreate([pattern], XsdVersion.V11, null, out var facet, out _);
        var restricted = new AtomicDescriptor<XsdBigDateTime>("r", type, null, [facet!]);

        await Assert.That(restricted.Validate(value.AsSpan()).IsValid).IsEqualTo(valid);
    }

    [Test]
    [Arguments(ExplicitTimezoneMode.Required, "100000000000000000-01-01T00:00:00Z", true)]
    [Arguments(ExplicitTimezoneMode.Required, "100000000000000000-01-01T00:00:00", false)]
    [Arguments(ExplicitTimezoneMode.Prohibited, "100000000000000000-01-01T00:00:00", true)]
    [Arguments(ExplicitTimezoneMode.Prohibited, "100000000000000000-01-01T00:00:00+01:00", false)]
    [Arguments(ExplicitTimezoneMode.Optional, "100000000000000000-01-01T00:00:00", true)]
    [Arguments(ExplicitTimezoneMode.Optional, "100000000000000000-01-01T00:00:00Z", true)]
    public async Task DateTime_ExplicitTimezone_FollowsTheMode(ExplicitTimezoneMode mode, string value, bool valid)
    {
        var type = BigTemporalDatatypes.DateTime(XsdDateTimeKind.DateTime, XsdVersion.V11);
        var restricted = new AtomicDescriptor<XsdBigDateTime>("r", type, null, [new BigExplicitTimezoneFacet(mode)]);

        await Assert.That(restricted.Validate(value.AsSpan()).IsValid).IsEqualTo(valid);
    }

    [Test]
    public async Task ExplicitTimezone_UndefinedMode_Throws() =>
        await Assert
            .That(() => new BigExplicitTimezoneFacet((ExplicitTimezoneMode)42))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    [Arguments(-1)]
    [Arguments(8)]
    public async Task DateTime_UndefinedKind_Throws(int kind) =>
        await Assert
            .That(() => BigTemporalDatatypes.DateTime((XsdDateTimeKind)kind, XsdVersion.V11))
            .Throws<ArgumentOutOfRangeException>();
}
