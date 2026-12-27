namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Duration;

using System;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Ordered;

/// <summary>Values whose month count fits a 32-bit integer stay on the inline path of the big duration and dateTime descriptors and allocate nothing (#2434); a larger month count is a heap BigInteger by design.</summary>
public class BigTemporalAllocationTests
{
    private const int Warmups = 50;

    [Test]
    [Arguments("P1Y2M3DT4H5M6.5S")]
    [Arguments("-P1D")]
    [Arguments("PT0S")]
    [Arguments("P2147483647M")]
    public async Task Duration_WithinCap_ParseAndValidateAllocateNothing(string lexical)
    {
        var type = BigTemporalDatatypes.Duration(XsdVersion.V11);
        var parsed = type.Parse(lexical.AsSpan());

        AllocationAssert.NoAllocation(() => _ = type.Parse(lexical.AsSpan()), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = type.Validate(lexical.AsSpan()), warmups: Warmups);

        await Assert.That(parsed.Success).IsTrue();
    }

    [Test]
    [Arguments("2024-02-29T12:30:45.25Z")]
    [Arguments("2024-02-29T12:30:45")]
    [Arguments("-0001-01-01T00:00:00+14:00")]
    public async Task DateTime_WithinCap_ParseAndValidateAllocateNothing(string lexical)
    {
        var type = BigTemporalDatatypes.DateTime(XsdDateTimeKind.DateTime, XsdVersion.V11);
        var parsed = type.Parse(lexical.AsSpan());

        AllocationAssert.NoAllocation(() => _ = type.Parse(lexical.AsSpan()), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = type.Validate(lexical.AsSpan()), warmups: Warmups);

        await Assert.That(parsed.Success).IsTrue();
    }

    [Test]
    public async Task Duration_BoundFacet_WithinCap_ValidateAllocatesNothing()
    {
        var type = BigTemporalDatatypes.Duration(XsdVersion.V11);
        var restricted = new AtomicDescriptor<XsdBigDuration>(
            "r",
            type,
            null,
            [new BoundFacet<XsdBigDuration>(FacetKind.MaxInclusive, type, type.Parse("P10D".AsSpan()).Value)]
        );

        AllocationAssert.NoAllocation(() => _ = restricted.Validate("P5D".AsSpan()), warmups: Warmups);

        await Assert.That(restricted.Validate("P5D".AsSpan()).IsValid).IsTrue();
    }
}
