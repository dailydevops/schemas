namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Contracts;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Ordered;
using NetEvolve.Schemas.Xml.Datatypes.Numeric;

/// <summary>Every built-in type reports its facets and fixed flags as XSD 1.1 Part 2 (appendix F, built-in facets) lists them.</summary>
public class BuiltInFacetTableTests
{
    // whiteSpace is not fixed on the string family; anySimpleType and anyAtomicType carry no facets; a union fixes nothing.
    private static readonly HashSet<string> NoFixedWhiteSpace =
    [
        "string",
        "normalizedString",
        "token",
        "language",
        "Name",
        "NCName",
        "NMTOKEN",
        "ID",
        "IDREF",
        "ENTITY",
        "anySimpleType",
        "anyAtomicType",
    ];

    // The inclusive bounds of the integer family, from the specification (sections 3.4.13 to 3.4.24); null is unbounded.
    private static readonly Dictionary<string, (BigInteger? Min, BigInteger? Max)> IntegerBounds = new()
    {
        ["integer"] = (null, null),
        ["nonPositiveInteger"] = (null, BigInteger.Zero),
        ["negativeInteger"] = (null, BigInteger.MinusOne),
        ["long"] = (long.MinValue, long.MaxValue),
        ["int"] = (int.MinValue, int.MaxValue),
        ["short"] = (short.MinValue, short.MaxValue),
        ["byte"] = (sbyte.MinValue, sbyte.MaxValue),
        ["nonNegativeInteger"] = (BigInteger.Zero, null),
        ["unsignedLong"] = (BigInteger.Zero, ulong.MaxValue),
        ["unsignedInt"] = (BigInteger.Zero, uint.MaxValue),
        ["unsignedShort"] = (BigInteger.Zero, ushort.MaxValue),
        ["unsignedByte"] = (BigInteger.Zero, byte.MaxValue),
        ["positiveInteger"] = (BigInteger.One, null),
    };

    public static IEnumerable<string> TypeNames() => BuiltInDatatypes.For(XsdVersion.V11).All.Select(d => d.Name);

    [Test]
    [MethodDataSource(nameof(TypeNames))]
    public async Task BuiltInType_FixedFlags_MatchTheSpecificationTable(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var type = BuiltInDatatypes.For(XsdVersion.V11).Get(name);

        await Assert.That(type).IsAssignableTo<IFixedFacetSource>();
        var fixedFacets = ((IFixedFacetSource)type).FixedFacets;
        var whiteSpace = type.Variety != DatatypeVariety.Union && !NoFixedWhiteSpace.Contains(name);

        await Assert.That(fixedFacets.Contains(FacetKind.WhiteSpace)).IsEqualTo(whiteSpace).Because(name);
        await Assert
            .That(fixedFacets.Contains(FacetKind.FractionDigits))
            .IsEqualTo(IntegerBounds.ContainsKey(name))
            .Because(name);
        foreach (var kind in Enum.GetValues<FacetKind>())
        {
            if (kind is not (FacetKind.WhiteSpace or FacetKind.FractionDigits))
            {
                await Assert.That(fixedFacets.Contains(kind)).IsFalse().Because($"{name} {kind}");
            }
        }
    }

    [Test]
    [MethodDataSource(nameof(TypeNames))]
    public async Task BuiltInType_ReadableFacetValues_MatchTheSpecificationTable(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var type = BuiltInDatatypes.For(XsdVersion.V11).Get(name);
        BigInteger? min = null;
        BigInteger? max = null;
        DurationKind? shape = null;
        foreach (var facet in type.Facets)
        {
            switch (facet)
            {
                case IntegerBound { Kind: FacetKind.MinInclusive } bound:
                    min = bound.Value.Value;
                    break;
                case IntegerBound { Kind: FacetKind.MaxInclusive } bound:
                    max = bound.Value.Value;
                    break;
                case DurationShapeFacet shapeFacet:
                    shape = shapeFacet.Shape;
                    break;
            }
        }

        var (expectedMin, expectedMax) = IntegerBounds.GetValueOrDefault(name);
        await Assert.That(min).IsEqualTo(expectedMin).Because(name);
        await Assert.That(max).IsEqualTo(expectedMax).Because(name);
        await Assert
            .That(shape)
            .IsEqualTo(
                name switch
                {
                    "yearMonthDuration" => DurationKind.YearMonth,
                    "dayTimeDuration" => DurationKind.DayTime,
                    _ => (DurationKind?)null,
                }
            )
            .Because(name);
    }

    [Test]
    public async Task FacetValues_AreReadable()
    {
        var integer = (AtomicDescriptor<XsdInteger>)BuiltInDatatypes.For(XsdVersion.V11).Get("byte");
        var bound = new BoundFacet<XsdInteger>(FacetKind.MaxInclusive, integer, new XsdInteger(5));

        await Assert.That(bound.Value).IsEqualTo(new XsdInteger(5));
        await Assert.That(new TotalDigitsFacet(7).Value).IsEqualTo(7);
        await Assert.That(new FractionDigitsFacet(2).Value).IsEqualTo(2);
    }
}
