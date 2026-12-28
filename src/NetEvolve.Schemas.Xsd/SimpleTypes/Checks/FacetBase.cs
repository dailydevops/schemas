namespace NetEvolve.Schemas.Xsd.SimpleTypes.Checks;

using System;
using System.Collections.Generic;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Ordered;
using NetEvolve.Schemas.Xml.Datatypes.Numeric;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.SchemaDocuments;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;

/// <summary>
/// What the facet check needs to know about a base type: its variety, its nearest built-in datatype, its primitive family, and the
/// effective facets that the base type carries.
/// </summary>
/// <remarks>
/// <para>
/// The family comes from the root of the base type chain, which is a built-in type of the Xml package. A list or union has no
/// primitive and no datatype; its facets are the ones the definition lists.
/// </para>
/// <para>
/// Limitations: the facets of the built-in types are read from the facet list of the datatype, and the flags that the type system
/// fixes from <see cref="IFixedFacetSource"/>; the fixed zero of <c>fractionDigits</c> for the integer family is implied by the flag, because
/// the integer types do not list the facet. Facets that no check models, such as <c>assertions</c>, are ignored. A list or union definition has no
/// datatype; a list definition fixes <c>whiteSpace</c>, a union definition fixes nothing.
/// </para>
/// </remarks>
internal sealed class FacetBase
{
    private readonly IDatatypeDescriptor? _descriptor;
    private readonly IReadOnlyList<IFacet> _facets;
    private readonly SimpleTypeDefinition? _definition;

    private FacetBase(
        DatatypeVariety variety,
        IDatatypeDescriptor? descriptor,
        PrimitiveKind primitive,
        IReadOnlyList<IFacet> facets,
        FacetBase? item = null,
        IReadOnlyList<SimpleTypeDefinition>? members = null,
        SimpleTypeDefinition? definition = null
    )
    {
        _definition = definition;
        Item = item;
        Members = members ?? [];
        Variety = variety;
        _descriptor = descriptor;
        Primitive = primitive;
        _facets = definition is null ? facets : [];
    }

    /// <summary>Gets the variety.</summary>
    public DatatypeVariety Variety { get; }

    /// <summary>Gets the primitive family, <see cref="PrimitiveKind.None"/> for lists and unions.</summary>
    public PrimitiveKind Primitive { get; }

    /// <summary>Gets the nearest built-in datatype, <see langword="null"/> for a list or union definition.</summary>
    public IDatatypeDescriptor? Descriptor => _descriptor;

    /// <summary>Gets the description of the item type of a list, <see langword="null"/> for other varieties and for a list whose item type is not atomic.</summary>
    public FacetBase? Item { get; }

    /// <summary>Gets the member types of a union definition in declaration order, empty for other varieties and for a built-in union.</summary>
    public IReadOnlyList<SimpleTypeDefinition> Members { get; }

    /// <summary>Gets a value indicating whether the base type already carries an <c>enumeration</c> facet.</summary>
    public bool HasEnumeration
    {
        get
        {
            if (_definition is not null)
            {
                return _definition.HasEnumeration;
            }

            for (var i = 0; i < _facets.Count; i++)
            {
                if (_facets[i].Kind == FacetKind.Enumeration)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Determines whether a name satisfies every <c>QName</c> or <c>NOTATION</c> enumeration that the base type carries.</summary>
    /// <param name="name">The expanded name.</param>
    /// <returns><see langword="true"/> when the base type has no such enumeration, or every one lists the name.</returns>
    internal bool AdmitsName(XsdQName name)
    {
        if (_definition is { HasQNameEnumeration: false })
        {
            return true;
        }

        var facets = _definition?.Facets ?? _facets;
        for (var i = 0; i < facets.Count; i++)
        {
            if (facets[i] is QNameEnumerationFacet facet && !facet.IsSatisfiedBy(name))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Describes a base type.</summary>
    /// <param name="baseType">The base type.</param>
    /// <param name="version">The XSD version.</param>
    /// <returns>The description, <see langword="null"/> when the base is not a simple type that the check can see through.</returns>
    internal static FacetBase? Resolve(IXsdComponent baseType, XsdVersion version)
    {
        ArgumentNullException.ThrowIfNull(baseType);
        ArgumentOutOfRangeException.ThrowIfLessThan((int)version, (int)XsdVersion.V10);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)version, (int)XsdVersion.V11);

        return baseType switch
        {
            XsdBuiltInType { Descriptor: { } descriptor } => FromDescriptor(descriptor, descriptor.Facets, version),
            SimpleTypeDefinition definition => FromDefinition(definition, version),
            _ => null,
        };
    }

    /// <summary>Seeds the facets that the type system fixes for this family.</summary>
    /// <param name="inherited">The facets that the base type fixes.</param>
    /// <returns>The union of the inherited facets and the fixed facets of the family.</returns>
    internal FacetKindSet SeedFixed(FacetKindSet inherited) =>
        _descriptor switch
        {
            IFixedFacetSource source => inherited.Union(source.FixedFacets),
            null when Variety == DatatypeVariety.List => inherited.With(FacetKind.WhiteSpace),
            _ => inherited,
        };

    /// <summary>Determines whether an integer lies inside the inclusive bounds that the built-in base type lists.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when no bound of the datatype excludes <paramref name="value"/>.</returns>
    internal bool InIntegerRange(BigInteger value)
    {
        var facets = _descriptor?.Facets;
        for (var i = 0; facets is not null && i < facets.Count; i++)
        {
            if (
                facets[i] is IntegerBound bound
                && (bound.Kind == FacetKind.MinInclusive ? value < bound.Value.Value : value > bound.Value.Value)
            )
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Reads the effective length and whitespace facets of the base type.</summary>
    /// <param name="fixedFacets">The facets that the base type fixes.</param>
    /// <param name="ignoreBuiltInLengthBounds">Leave out <c>minLength</c> and <c>maxLength</c> that a built-in base type lists.</param>
    /// <returns>The facets of the base type.</returns>
    internal FacetSet CoreSet(FacetKindSet fixedFacets, bool ignoreBuiltInLengthBounds = false)
    {
        int? length = null;
        int? minLength = null;
        int? maxLength = null;
        var whiteSpace = DefaultWhiteSpace();
        if (_definition is not null)
        {
            // The definition resolved the effective value of every single-valued facet once; no list is walked.
            foreach (var kind in CoreKinds)
            {
                if (_definition.EffectiveFacet(kind) is { } effective)
                {
                    TakeCore(effective, ref length, ref minLength, ref maxLength, ref whiteSpace);
                }
            }
        }
        else
        {
            for (var i = 0; i < _facets.Count; i++)
            {
                TakeCore(_facets[i], ref length, ref minLength, ref maxLength, ref whiteSpace);
            }

            if (ignoreBuiltInLengthBounds)
            {
                minLength = null;
                maxLength = null;
            }
        }

        return new FacetSet(length, minLength, maxLength, whiteSpace, fixedFacets);
    }

    /// <summary>Reads the effective bounds and digits facets of the base type.</summary>
    /// <typeparam name="TValue">The value type of the bounds.</typeparam>
    /// <param name="fixedFacets">The facets that the base type fixes.</param>
    /// <returns>The facets of the base type.</returns>
    internal OrderedFacetSet<TValue> OrderedSet<TValue>(FacetKindSet fixedFacets)
        where TValue : struct
    {
        TValue? minInclusive = null;
        TValue? minExclusive = null;
        TValue? maxInclusive = null;
        TValue? maxExclusive = null;
        int? totalDigits = null;
        int? maxScale = null;
        int? minScale = null;

        // The integer family fixes fractionDigits at zero, which the datatype contract does not list.
        int? fractionDigits = _descriptor is IDatatypeDescriptor<XsdInteger> ? 0 : null;
        if (_definition is not null)
        {
            foreach (var kind in OrderedKinds)
            {
                if (_definition.EffectiveFacet(kind) is { } effective)
                {
                    TakeOrdered(
                        effective,
                        ref minInclusive,
                        ref minExclusive,
                        ref maxInclusive,
                        ref maxExclusive,
                        ref totalDigits,
                        ref fractionDigits,
                        ref maxScale,
                        ref minScale
                    );
                }
            }
        }
        else
        {
            for (var i = 0; i < _facets.Count; i++)
            {
                TakeOrdered(
                    _facets[i],
                    ref minInclusive,
                    ref minExclusive,
                    ref maxInclusive,
                    ref maxExclusive,
                    ref totalDigits,
                    ref fractionDigits,
                    ref maxScale,
                    ref minScale
                );
            }
        }

        return new OrderedFacetSet<TValue>(
            minInclusive,
            minExclusive,
            maxInclusive,
            maxExclusive,
            totalDigits,
            fractionDigits,
            null,
            fixedFacets,
            maxScale,
            minScale
        );
    }

    private static readonly FacetKind[] CoreKinds =
    [
        FacetKind.Length,
        FacetKind.MinLength,
        FacetKind.MaxLength,
        FacetKind.WhiteSpace,
    ];

    private static readonly FacetKind[] OrderedKinds =
    [
        FacetKind.MinInclusive,
        FacetKind.MinExclusive,
        FacetKind.MaxInclusive,
        FacetKind.MaxExclusive,
        FacetKind.TotalDigits,
        FacetKind.FractionDigits,
        FacetKind.MaxScale,
        FacetKind.MinScale,
    ];

    private static void TakeCore(
        IFacet facet,
        ref int? length,
        ref int? minLength,
        ref int? maxLength,
        ref WhitespaceMode whiteSpace
    )
    {
        switch (facet)
        {
            case LengthFacet length1:
                Take(length1.Kind, length1.Value, ref length, ref minLength, ref maxLength);
                break;
            case BinaryLengthFacet length2:
                Take(length2.Kind, length2.Value, ref length, ref minLength, ref maxLength);
                break;
            case WhiteSpaceFacet space:
                whiteSpace = space.Mode;
                break;
        }
    }

    private static void TakeOrdered<TValue>(
        IFacet facet,
        ref TValue? minInclusive,
        ref TValue? minExclusive,
        ref TValue? maxInclusive,
        ref TValue? maxExclusive,
        ref int? totalDigits,
        ref int? fractionDigits,
        ref int? maxScale,
        ref int? minScale
    )
        where TValue : struct
    {
        switch (facet)
        {
            case BoundFacet<TValue> { Kind: FacetKind.MinInclusive } bound:
                minInclusive = bound.Bound;
                break;
            case BoundFacet<TValue> { Kind: FacetKind.MinExclusive } bound:
                minExclusive = bound.Bound;
                break;
            case BoundFacet<TValue> { Kind: FacetKind.MaxInclusive } bound:
                maxInclusive = bound.Bound;
                break;
            case BoundFacet<TValue> bound:
                maxExclusive = bound.Bound;
                break;
            case TotalDigitsFacet digits:
                totalDigits = digits.Value;
                break;
            case FractionDigitsFacet digits:
                fractionDigits = digits.Value;
                break;
            case MaxScaleFacet scale:
                maxScale = scale.Value;
                break;
            case MinScaleFacet scale:
                minScale = scale.Value;
                break;
        }
    }

    private static FacetBase? FromDescriptor(
        IDatatypeDescriptor descriptor,
        IReadOnlyList<IFacet> facets,
        XsdVersion version,
        SimpleTypeDefinition? definition = null
    )
    {
        if (descriptor.Variety != DatatypeVariety.Atomic)
        {
            return new FacetBase(
                descriptor.Variety,
                descriptor,
                PrimitiveKind.None,
                facets,
                descriptor.Variety == DatatypeVariety.List ? ItemOf(descriptor, version) : null
            );
        }

        var primitive = PrimitiveOf(descriptor);

        // anySimpleType and anyAtomicType have no primitive; restricting them is not a facet restriction of a family.
        return primitive == PrimitiveKind.None
            ? null
            : new FacetBase(DatatypeVariety.Atomic, descriptor, primitive, facets, null, null, definition);
    }

    private static FacetBase? FromDefinition(SimpleTypeDefinition definition, XsdVersion version)
    {
        if (definition.Variety != DatatypeVariety.Atomic)
        {
            return new FacetBase(
                definition.Variety,
                null,
                PrimitiveKind.None,
                [],
                definition.Variety == DatatypeVariety.List ? ItemOf(definition, version) : null,
                definition.MemberTypes,
                definition
            );
        }

        var root = definition.Root;

        // The big temporal types are those of the compilation, not of the default registry.
        if (root.Datatype is IDatatypeDescriptor<XsdBigDateTime> or IDatatypeDescriptor<XsdBigDuration>)
        {
            return FromDescriptor(root.Datatype, [], version, definition);
        }

        return
            string.Equals(root.Name.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal)
            && BuiltInDatatypes.For(version).TryGet(root.Name.LocalName, out var descriptor)
            && descriptor is not null
            ? FromDescriptor(descriptor, [], version, definition)
            : null;
    }

    // The items of IDREFS, ENTITIES, and NMTOKENS are names, whose value space is the text; the Xml package does not expose their item type.
    private static FacetBase? ItemOf(SimpleTypeDefinition list, XsdVersion version)
    {
        if (list.ItemType is { } item)
        {
            return Atomic(FromDefinition(item, version));
        }

        var root = list.Root;

        return string.Equals(root.Name.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal)
            ? NameItem(root.Name.LocalName, version)
            : null;
    }

    private static FacetBase? ItemOf(IDatatypeDescriptor list, XsdVersion version) =>
        list is ListDescriptor { ItemType: var item }
            ? Atomic(FromDescriptor(item, item.Facets, version))
            : NameItem(list.Name, version);

    private static FacetBase? NameItem(string name, XsdVersion version) =>
        name is "IDREFS" or "ENTITIES" or "NMTOKENS"
        && BuiltInDatatypes.For(version).TryGet("string", out var text)
        && text is not null
            ? FromDescriptor(text, text.Facets, version)
            : null;

    private static FacetBase? Atomic(FacetBase? item) => item is { Variety: DatatypeVariety.Atomic } ? item : null;

    private static PrimitiveKind PrimitiveOf(IDatatypeDescriptor descriptor)
    {
        var root = descriptor;
        while (root.BaseType is { } parent)
        {
            root = parent;
        }

        return root.Name switch
        {
            "string" => PrimitiveKind.StringType,
            "boolean" => PrimitiveKind.Boolean,
            "decimal" => PrimitiveKind.DecimalType,
            "float" => PrimitiveKind.FloatType,
            "double" => PrimitiveKind.DoubleType,
            "duration" => PrimitiveKind.Duration,
            "dateTime" => PrimitiveKind.DateTime,
            "time" => PrimitiveKind.Time,
            "date" => PrimitiveKind.Date,
            "gYearMonth" => PrimitiveKind.GYearMonth,
            "gYear" => PrimitiveKind.GYear,
            "gMonthDay" => PrimitiveKind.GMonthDay,
            "gDay" => PrimitiveKind.GDay,
            "gMonth" => PrimitiveKind.GMonth,
            "hexBinary" => PrimitiveKind.HexBinary,
            "base64Binary" => PrimitiveKind.Base64Binary,
            "anyURI" => PrimitiveKind.AnyUri,
            "QName" => PrimitiveKind.QName,
            "NOTATION" => PrimitiveKind.Notation,
            "precisionDecimal" => PrimitiveKind.PrecisionDecimal,
            _ => PrimitiveKind.None,
        };
    }

    private static void Take(FacetKind kind, int value, ref int? length, ref int? minLength, ref int? maxLength)
    {
        switch (kind)
        {
            case FacetKind.Length:
                length = value;
                break;
            case FacetKind.MinLength:
                minLength = value;
                break;
            default:
                maxLength = value;
                break;
        }
    }

    // The mode that the datatype applies when no whiteSpace facet says otherwise (Datatypes section 4.3.6).
    private WhitespaceMode DefaultWhiteSpace() =>
        _descriptor?.Name switch
        {
            "string" => WhitespaceMode.Preserve,
            "normalizedString" => WhitespaceMode.Replace,
            _ => WhitespaceMode.Collapse,
        };
}
