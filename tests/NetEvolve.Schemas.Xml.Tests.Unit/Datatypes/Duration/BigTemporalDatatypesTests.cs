namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Duration;

using System;
using System.Numerics;
using System.Reflection;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Ordered;

/// <summary>The big-typed lexical mappings validate the ordered facets beyond the 17-digit cap (#2434).</summary>
public class BigTemporalDatatypesTests
{
    private static ValidationResult ValidateDuration(FacetKind kind, string bound, string value)
    {
        var type = BigTemporalDatatypes.Duration(XsdVersion.V11);
        var parsed = type.Parse(bound.AsSpan());
        var restricted = new AtomicDescriptor<XsdBigDuration>(
            "r",
            type,
            null,
            [new BoundFacet<XsdBigDuration>(kind, type, parsed.Value)]
        );
        return restricted.Validate(value.AsSpan());
    }

    private static ValidationResult ValidateDateTime(FacetKind kind, string bound, string value)
    {
        var type = BigTemporalDatatypes.DateTime(XsdDateTimeKind.DateTime, XsdVersion.V11);
        var parsed = type.Parse(bound.AsSpan());
        var restricted = new AtomicDescriptor<XsdBigDateTime>(
            "r",
            type,
            null,
            [new BoundFacet<XsdBigDateTime>(kind, type, parsed.Value)]
        );
        return restricted.Validate(value.AsSpan());
    }

    [Test]
    [Arguments(FacetKind.MaxInclusive, "P100000000000000000M", "P99999999999999999M", true)]
    [Arguments(FacetKind.MaxInclusive, "P100000000000000000M", "P100000000000000000M", true)]
    [Arguments(FacetKind.MaxInclusive, "P100000000000000000M", "P100000000000000001M", false)]
    [Arguments(FacetKind.MinExclusive, "P100000000000000000M", "P100000000000000000M", false)]
    [Arguments(FacetKind.MinInclusive, "-P100000000000000000M", "-P100000000000000001M", false)]
    [Arguments(FacetKind.MaxInclusive, "P1Y", "P365D", false)]
    [Arguments(FacetKind.MaxInclusive, "P1Y", "P364D", true)]
    public async Task Duration_BoundFacet_FollowsTheBigOrder(FacetKind kind, string bound, string value, bool valid)
    {
        var result = ValidateDuration(kind, bound, value);

        await Assert.That(result.IsValid).IsEqualTo(valid);
    }

    [Test]
    [Arguments("P100000000000000000M")]
    [Arguments("P99999999999999999M")]
    [Arguments("PT0S")]
    public async Task Duration_BeyondTheCap_IsLexicallyValid(string lexical)
    {
        var result = BigTemporalDatatypes.Duration(XsdVersion.V11).Validate(lexical.AsSpan());

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments("P1D1Y")]
    [Arguments("P100000000000000000D")]
    public async Task Duration_Invalid_IsRejected(string lexical)
    {
        var result = BigTemporalDatatypes.Duration(XsdVersion.V11).Validate(lexical.AsSpan());

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    [Arguments(FacetKind.MaxInclusive, "100000000000000000-01-01T00:00:00Z", "99999999999999999-12-31T23:59:59Z", true)]
    [Arguments(
        FacetKind.MaxInclusive,
        "100000000000000000-01-01T00:00:00Z",
        "100000000000000001-01-01T00:00:00Z",
        false
    )]
    [Arguments(
        FacetKind.MinInclusive,
        "-100000000000000000-01-01T00:00:00Z",
        "-100000000000000001-01-01T00:00:00Z",
        false
    )]
    [Arguments(FacetKind.MinExclusive, "2000-01-01T00:00:00Z", "2000-01-01T00:00:01Z", true)]
    public async Task DateTime_BoundFacet_FollowsTheBigTimeline(FacetKind kind, string bound, string value, bool valid)
    {
        var result = ValidateDateTime(kind, bound, value);

        await Assert.That(result.IsValid).IsEqualTo(valid);
    }

    [Test]
    public async Task DateTime_WithoutTimezoneInsideTheWindow_FailsTheBound()
    {
        var result = ValidateDateTime(
            FacetKind.MinInclusive,
            "100000000000000000-01-01T12:00:00Z",
            "100000000000000000-01-01T20:00:00"
        );

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task DateTime_InvalidForm_IsRejected()
    {
        var result = BigTemporalDatatypes
            .DateTime(XsdDateTimeKind.DateTime, XsdVersion.V11)
            .Validate("100000000000000000-13-01T00:00:00Z".AsSpan());

        await Assert.That(result.IsValid).IsFalse();
    }

    private static ILexicalMapping<T> MappingOf<T>(AtomicDescriptor<T> type) =>
        (ILexicalMapping<T>)
            typeof(AtomicDescriptor<T>)
                .GetField("_mapping", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(type)!;

    [Test]
    public async Task Duration_IdentityAndOrderedFlag_FollowTheValues()
    {
        var type = BigTemporalDatatypes.Duration(XsdVersion.V11);
        var a = type.Parse("P100000000000000000M".AsSpan()).Value;
        var b = type.Parse("P100000000000000000M".AsSpan()).Value;
        var c = type.Parse("P1M".AsSpan()).Value;

        await Assert.That(type.IsOrdered).IsTrue();
        await Assert.That(type.IsIdentical(in a, in b)).IsTrue();
        await Assert.That(type.IsIdentical(in a, in c)).IsFalse();
    }

    [Test]
    public async Task DateTime_IdentityAndOrderedFlag_FollowTheValues()
    {
        var type = BigTemporalDatatypes.DateTime(XsdDateTimeKind.DateTime, XsdVersion.V11);
        var a = type.Parse("100000000000000000-01-01T00:00:00Z".AsSpan()).Value;
        var b = type.Parse("100000000000000000-01-01T00:00:00Z".AsSpan()).Value;
        var c = type.Parse("2000-01-01T00:00:00Z".AsSpan()).Value;

        await Assert.That(type.IsOrdered).IsTrue();
        await Assert.That(type.IsIdentical(in a, in b)).IsTrue();
        await Assert.That(type.IsIdentical(in a, in c)).IsFalse();
    }

    [Test]
    public async Task Duration_Map_ReadsTheValueWithoutTheFusedPath()
    {
        var mapping = MappingOf(BigTemporalDatatypes.Duration(XsdVersion.V11));

        var value = mapping.Map("P100000000000000000M".AsSpan(), WhitespaceMode.Collapse, XsdVersion.V11);

        await Assert.That(value.Months).IsEqualTo(BigInteger.Pow(10, 17));
        await Assert.That(mapping.Whitespace).IsEqualTo(WhitespaceMode.Collapse);
    }

    [Test]
    public async Task DateTime_Map_ReadsTheValueWithoutTheFusedPath()
    {
        var type = BigTemporalDatatypes.DateTime(XsdDateTimeKind.Date, XsdVersion.V11);
        var mapping = MappingOf(type);

        var value = mapping.Map("100000000000000000-01-01".AsSpan(), WhitespaceMode.Collapse, XsdVersion.V11);

        await Assert.That(value.Year).IsEqualTo(BigInteger.Pow(10, 17));
        await Assert.That(mapping.Whitespace).IsEqualTo(WhitespaceMode.Collapse);
    }
}
