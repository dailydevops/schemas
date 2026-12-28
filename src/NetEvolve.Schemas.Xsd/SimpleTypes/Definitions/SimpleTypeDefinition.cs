namespace NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.SchemaDocuments;
using NetEvolve.Schemas.Xsd.SimpleTypes.Checks;

/// <summary>
/// A simple type definition by restriction, list, or union (Structures section 3.14; Datatypes section 4.1). Immutable; the
/// factories take resolved components and report a violation of Simple Type Restriction (cos-st-restricts) as a located issue.
/// </summary>
/// <remarks>
/// Limitations: the base type of a list or union (<c>anySimpleType</c>) is not modeled, so <see cref="BaseType"/> is
/// <see langword="null"/> for them; <see cref="FromDatatype"/> cannot read item or member types from the datatype contract; own
/// facets are supplied as datatype facets, and checking that they restrict the base validly is XSD-54.
/// </remarks>
internal sealed partial class SimpleTypeDefinition : IXsdComponent
{
    private const XsdDerivationMethod SimpleMethods =
        XsdDerivationMethod.Restriction
        | XsdDerivationMethod.List
        | XsdDerivationMethod.Union
        | XsdDerivationMethod.Extension;

    private static readonly IReadOnlyList<SimpleTypeDefinition> NoMembers = [];

    // One slot per facet kind: the cache of the effective single-valued facets (see EffectiveFacet).
    private static readonly int KindSlots = ComputeKindSlots();

    private readonly IFacet?[] _effective;
    private IReadOnlyList<IFacet>? _facets;
    private SimpleTypeValidator? _validator;
    private int _validatorReady;

    private SimpleTypeDefinition(
        XPathQName name,
        DocumentLocation location,
        XsdDerivationMethod final,
        DatatypeVariety variety,
        SimpleTypeDefinition? baseType,
        SimpleTypeDefinition? itemType,
        IReadOnlyList<SimpleTypeDefinition> memberTypes,
        IReadOnlyList<IFacet> ownFacets,
        IDatatypeDescriptor? datatype = null,
        int builtInFacets = 0,
        bool ownIsComplete = false,
        bool declaresEnumeration = false
    )
    {
        Name = name;
        Location = location;
        Final = final & SimpleMethods;
        Variety = variety;
        BaseType = baseType;
        ItemType = itemType;
        MemberTypes = memberTypes;
        OwnFacets = ownFacets;
        Datatype = datatype;
        BuiltInFacets = builtInFacets;
        ContainsList = ComputeContainsList(variety, memberTypes);
        InvolvesQName = ComputeInvolvesQName(name, variety, baseType, itemType, memberTypes);
        MayCarryId = MayReach(IsIdTypeName, name, baseType, itemType, memberTypes, static t => t.MayCarryId);
        MayCarryEntity = MayReach(IsEntityTypeName, name, baseType, itemType, memberTypes, static t =>
            t.MayCarryEntity
        );
        Root = baseType?.Root ?? this;

        // A root (built-in, list, union) already lists all its facets; a restriction resolves them on demand from its parent link.
        _facets = ownIsComplete ? ownFacets : null;
        _effective = ResolveEffective(baseType, ownFacets);
        HasEnumeration =
            baseType?.HasEnumeration == true || declaresEnumeration || Contains(ownFacets, FacetKind.Enumeration);
        HasQNameEnumeration = baseType?.HasQNameEnumeration == true || ContainsQNameEnumeration(ownFacets);
    }

    /// <inheritdoc />
    public XsdComponentKind Kind => XsdComponentKind.SimpleType;

    /// <inheritdoc />
    public XPathQName Name { get; }

    /// <inheritdoc />
    public DocumentLocation Location { get; }

    /// <summary>Gets the one-based document-order number of an anonymous type within its schema document, zero for a named type.</summary>
    public int AnonymousOrdinal { get; internal set; }

    /// <summary>Gets the name of the item or member type that no document declares, <see langword="default"/> when the type is complete (Structures 1.0, 5.3). A type with an absent component stands in as <c>anySimpleType</c> and is invalid where it is used.</summary>
    internal XPathQName AbsentTypeName { get; set; }

    /// <summary>Gets or sets a value indicating whether the length facets of a QName or NOTATION restriction are evaluated (switch <c>EnforceLengthFacetsOnQName</c>); set before the first validation. The facets need the namespace of the name, so <c>QNameResolution</c> evaluates them.</summary>
    internal bool EnforceQNameLength { get; set; }

    /// <summary>Gets a value indicating whether the type has no name.</summary>
    public bool IsAnonymous => Name == default;

    /// <summary>Gets the methods that may not derive further types from this one.</summary>
    public XsdDerivationMethod Final { get; }

    /// <summary>Gets the variety.</summary>
    public DatatypeVariety Variety { get; }

    /// <summary>Gets the base type, <see langword="null"/> for a built-in, list, or union.</summary>
    public SimpleTypeDefinition? BaseType { get; }

    /// <summary>Gets the item type of a list variety, <see langword="null"/> otherwise.</summary>
    public SimpleTypeDefinition? ItemType { get; }

    /// <summary>Gets the member types of a union variety in declaration order, empty otherwise.</summary>
    public IReadOnlyList<SimpleTypeDefinition> MemberTypes { get; }

    /// <summary>Gets the facets this step adds itself; the facets of its base types are reached through <see cref="BaseType"/>.</summary>
    internal IReadOnlyList<IFacet> OwnFacets { get; }

    /// <summary>
    /// Gets the effective facets: the built-in ones of the root datatype, then the inherited and the own ones. A facet that holds
    /// one value (a length, a bound, the digits, the white space, the time zone) replaces the one of the same kind that an earlier
    /// step added, so the list grows with the number of patterns, enumerations, and assertions, not with the length of the chain.
    /// It is resolved from the chain on first use and kept; the compiler itself reads the cached single-valued facets and the
    /// flags instead, so a chain costs no list per step.
    /// </summary>
    public IReadOnlyList<IFacet> Facets => Volatile.Read(ref _facets) ?? ResolveFacets();

    /// <summary>Gets a value indicating whether the type or one of its base types carries an <c>enumeration</c> facet.</summary>
    internal bool HasEnumeration { get; }

    /// <summary>Gets a value indicating whether the type or one of its base types carries a <c>QName</c> or <c>NOTATION</c> enumeration.</summary>
    internal bool HasQNameEnumeration { get; }

    /// <summary>
    /// Gets the effective facet of a kind that holds one value: the one of the nearest step in the base chain, the built-in one when
    /// no step sets it. The lookup is resolved when the type is created, so it costs one array read per call.
    /// </summary>
    /// <param name="kind">The kind; it must hold one value.</param>
    /// <returns>The facet, <see langword="null"/> when no step of the chain sets it.</returns>
    internal IFacet? EffectiveFacet(FacetKind kind) => (int)kind < _effective.Length ? _effective[(int)kind] : null;

    /// <summary>Gets the type at the root of the restriction chain, the type itself for a built-in, list, or union; computed once at construction.</summary>
    internal SimpleTypeDefinition Root { get; }

    /// <summary>Gets a value indicating whether the type is a list or a union that has a list among its members, at any depth; computed once at construction.</summary>
    internal bool ContainsList { get; }

    /// <summary>Gets a value indicating whether the type is, or derives from, <c>QName</c> or <c>NOTATION</c>, or is a list or union with such an item or member; computed once at construction.</summary>
    internal bool InvolvesQName { get; }

    /// <summary>
    /// Gets a value indicating whether a value of this type can reach <c>xs:ID</c>, <c>xs:IDREF</c>, <c>xs:IDREFS</c>, or
    /// <c>xs:NOTATION</c> through its own name, its base type, its item type, or a member type. Conservative: <see langword="false"/>
    /// means the ID listener has nothing to do for the type.
    /// </summary>
    internal bool MayCarryId { get; }

    /// <summary>Gets a value indicating whether a value of this type can reach <c>xs:ENTITY</c> or <c>xs:ENTITIES</c> (see <see cref="MayCarryId"/>).</summary>
    internal bool MayCarryEntity { get; }

    /// <summary>Gets the compiled validator of the facets this type adds to its built-in root, <see langword="null"/> when there are none or they cannot be compiled; compiled on first use.</summary>
    internal SimpleTypeValidator? Validator
    {
        get
        {
            if (Volatile.Read(ref _validatorReady) == 0)
            {
                _validator = CreateValidator();
                Volatile.Write(ref _validatorReady, 1);
            }

            return _validator;
        }
    }

    /// <summary>
    /// Gets the datatype that assesses an atomic type with its own facets, or the built-in datatype that a type derives from when no
    /// descriptor can carry its own facets (a restriction of <c>anyURI</c>, or of a built-in list); <see langword="null"/> for a list
    /// or a union that the schema defines.
    /// </summary>
    internal IDatatypeDescriptor? ValueDescriptor => Validator?.Atomic ?? Datatype;

    /// <summary>Gets the datatype of the built-in root of the chain, <see langword="null"/> for a list or a union that the schema defines.</summary>
    internal IDatatypeDescriptor? Datatype { get; }

    private int BuiltInFacets { get; }

    /// <summary>Wraps a datatype of the Xml package, for example a built-in, as a component.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="location">The location.</param>
    /// <param name="datatype">The datatype that supplies variety and facets.</param>
    /// <param name="final">The final set.</param>
    /// <returns>The definition.</returns>
    internal static SimpleTypeDefinition FromDatatype(
        XPathQName name,
        DocumentLocation location,
        IDatatypeDescriptor datatype,
        XsdDerivationMethod final = XsdDerivationMethod.None
    )
    {
        ArgumentNullException.ThrowIfNull(datatype);

        return new(
            name,
            location,
            final,
            datatype.Variety,
            null,
            null,
            NoMembers,
            datatype.Facets,
            datatype,
            datatype.Facets.Count,
            true
        );
    }

    /// <summary>Defines a type by restriction; variety, item type, and member types come from the base type.</summary>
    /// <param name="name">The expanded name, <see langword="default"/> when anonymous.</param>
    /// <param name="location">The location of the declaration.</param>
    /// <param name="final">The final set.</param>
    /// <param name="baseType">The resolved base type.</param>
    /// <param name="facets">The own facets, added after the inherited ones.</param>
    /// <param name="reporter">The reporter.</param>
    /// <param name="declaresEnumeration">Whether the restriction states an <c>enumeration</c>, also when it builds no facet for it.</param>
    /// <returns>The definition, <see langword="null"/> after an issue was reported.</returns>
    internal static SimpleTypeDefinition? Restrict(
        XPathQName name,
        DocumentLocation location,
        XsdDerivationMethod final,
        IXsdComponent baseType,
        IReadOnlyList<IFacet> facets,
        XsdIssueReporter reporter,
        bool declaresEnumeration = false
    )
    {
        ArgumentNullException.ThrowIfNull(baseType);
        ArgumentNullException.ThrowIfNull(facets);
        ArgumentNullException.ThrowIfNull(reporter);

        if (baseType is not SimpleTypeDefinition parent)
        {
            Report(reporter, location, "The base type of a restriction must be a simple type.");
            return null;
        }

        if (IsAnyAtomicType(parent))
        {
            Report(reporter, location, "The base type of a restriction must not be anyAtomicType.");
            return null;
        }

        if ((parent.Final & XsdDerivationMethod.Restriction) != XsdDerivationMethod.None)
        {
            Report(reporter, location, "The base type is final for restriction.");
            return null;
        }

        return new(
            name,
            location,
            final,
            parent.Variety,
            parent,
            parent.ItemType,
            parent.MemberTypes,
            facets,
            parent.Datatype,
            parent.BuiltInFacets,
            declaresEnumeration: declaresEnumeration
        );
    }

    /// <summary>Defines a list type.</summary>
    /// <param name="name">The expanded name, <see langword="default"/> when anonymous.</param>
    /// <param name="location">The location of the declaration.</param>
    /// <param name="final">The final set.</param>
    /// <param name="itemType">The resolved item type: atomic, or a union of atomic types.</param>
    /// <param name="facets">The own facets.</param>
    /// <param name="reporter">The reporter.</param>
    /// <returns>The definition, <see langword="null"/> after an issue was reported.</returns>
    internal static SimpleTypeDefinition? List(
        XPathQName name,
        DocumentLocation location,
        XsdDerivationMethod final,
        IXsdComponent itemType,
        IReadOnlyList<IFacet> facets,
        XsdIssueReporter reporter
    )
    {
        ArgumentNullException.ThrowIfNull(itemType);
        ArgumentNullException.ThrowIfNull(facets);
        ArgumentNullException.ThrowIfNull(reporter);

        if (itemType is not SimpleTypeDefinition item)
        {
            Report(reporter, location, "The item type of a list must be a simple type.");
            return null;
        }

        if (IsAnyAtomicType(item))
        {
            Report(reporter, location, "The item type of a list must not be anyAtomicType.");
            return null;
        }

        if (item.ContainsList)
        {
            Report(reporter, location, "The item type of a list must be atomic or a union of atomic types.");
            return null;
        }

        if ((item.Final & XsdDerivationMethod.List) != XsdDerivationMethod.None)
        {
            Report(reporter, location, "The item type is final for list.");
            return null;
        }

        return new(
            name,
            location,
            final,
            DatatypeVariety.List,
            null,
            item,
            NoMembers,
            Combine(null, facets),
            null,
            0,
            true
        );
    }

    /// <summary>Defines a union type.</summary>
    /// <param name="name">The expanded name, <see langword="default"/> when anonymous.</param>
    /// <param name="location">The location of the declaration.</param>
    /// <param name="final">The final set.</param>
    /// <param name="memberTypes">The resolved member types in declaration order.</param>
    /// <param name="facets">The own facets.</param>
    /// <param name="reporter">The reporter.</param>
    /// <returns>The definition, <see langword="null"/> after an issue was reported.</returns>
    internal static SimpleTypeDefinition? Union(
        XPathQName name,
        DocumentLocation location,
        XsdDerivationMethod final,
        IReadOnlyList<IXsdComponent> memberTypes,
        IReadOnlyList<IFacet> facets,
        XsdIssueReporter reporter
    )
    {
        ArgumentNullException.ThrowIfNull(memberTypes);
        ArgumentNullException.ThrowIfNull(facets);
        ArgumentNullException.ThrowIfNull(reporter);

        var members = new SimpleTypeDefinition[memberTypes.Count];
        for (var i = 0; i < members.Length; i++)
        {
            if (memberTypes[i] is not SimpleTypeDefinition member)
            {
                Report(reporter, location, "Every member type of a union must be a simple type.");
                return null;
            }

            if ((member.Final & XsdDerivationMethod.Union) != XsdDerivationMethod.None)
            {
                Report(reporter, location, "A member type is final for union.");
                return null;
            }

            members[i] = member;
        }

        return new(
            name,
            location,
            final,
            DatatypeVariety.Union,
            null,
            null,
            members,
            Combine(null, facets),
            null,
            0,
            true
        );
    }

    // The nearest type of the chain, this one included, that adds facets or has no base: the one whose list is the effective list.
    private SimpleTypeDefinition FacetOwner()
    {
        var owner = this;
        while (owner.OwnFacets.Count == 0 && owner.BaseType is { } parent)
        {
            owner = parent;
        }

        return owner;
    }

    private IReadOnlyList<IFacet> ResolveFacets()
    {
        var owner = FacetOwner();
        if (!ReferenceEquals(owner, this))
        {
            // A restriction without own facets shares the list of its base type.
            return Publish(owner.Facets);
        }

        // Walks up to the nearest type whose list is known, then adds the steps one after the other on one working list.
        var steps = new List<SimpleTypeDefinition>();
        var anchor = this;
        while (anchor._facets is null && anchor.BaseType is { } parent)
        {
            if (anchor.OwnFacets.Count > 0)
            {
                steps.Add(anchor);
            }

            anchor = parent;
        }

        var known = Volatile.Read(ref anchor._facets) ?? anchor.ResolveFacets();
        var all = new List<IFacet>(known.Count + OwnFacets.Count);
        all.AddRange(known);
        for (var i = steps.Count - 1; i >= 0; i--)
        {
            AddStep(all, steps[i].OwnFacets, BuiltInFacets);
        }

        return Publish(all.ToArray());
    }

    // A concurrent caller computes an equal list; the first one published wins.
    private IReadOnlyList<IFacet> Publish(IReadOnlyList<IFacet> facets) =>
        Interlocked.CompareExchange(ref _facets, facets, null) ?? facets;

    // A facet that holds one value replaces the one of the same kind that an earlier step added; the built-in facets stay in front.
    private static void AddStep(List<IFacet> all, IReadOnlyList<IFacet> own, int builtIn)
    {
        for (var i = 0; i < own.Count; i++)
        {
            var kind = own[i].Kind;
            if (HoldsOneValue(kind))
            {
                var kept = builtIn;
                for (var j = builtIn; j < all.Count; j++)
                {
                    if (all[j].Kind != kind)
                    {
                        all[kept++] = all[j];
                    }
                }

                all.RemoveRange(kept, all.Count - kept);
            }

            all.Add(own[i]);
        }
    }

    private SimpleTypeValidator? CreateValidator()
    {
        // A restriction without own facets shares the validator of its base type.
        var owner = FacetOwner();
        return !ReferenceEquals(owner, this)
            ? owner.Validator
            : SimpleTypeValidator.Create(
                Name == default ? "anonymous" : Name.LocalName,
                Variety,
                Datatype,
                Facets,
                BuiltInFacets
            );
    }

    // The parent's cache, shared as long as the step sets no single-valued facet; copied once when it does.
    private static IFacet?[] ResolveEffective(SimpleTypeDefinition? parent, IReadOnlyList<IFacet> own)
    {
        var effective = parent?._effective;
        var copied = false;
        for (var i = 0; i < own.Count; i++)
        {
            var kind = own[i].Kind;
            if (HoldsOneValue(kind) && (int)kind < KindSlots)
            {
                if (!copied || effective is null)
                {
                    effective = effective is null ? new IFacet?[KindSlots] : (IFacet?[])effective.Clone();
                    copied = true;
                }

                effective[(int)kind] = own[i];
            }
        }

        return effective ?? new IFacet?[KindSlots];
    }

    private static int ComputeKindSlots()
    {
        var slots = 0;
        // The generic overload does not exist on netstandard2.0.
#pragma warning disable CA2263
        foreach (var kind in (FacetKind[])Enum.GetValues(typeof(FacetKind)))
#pragma warning restore CA2263
        {
            slots = Math.Max(slots, (int)kind + 1);
        }

        return slots;
    }

    private static bool Contains(IReadOnlyList<IFacet> facets, FacetKind kind)
    {
        for (var i = 0; i < facets.Count; i++)
        {
            if (facets[i].Kind == kind)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsQNameEnumeration(IReadOnlyList<IFacet> facets)
    {
        for (var i = 0; i < facets.Count; i++)
        {
            if (facets[i] is QNameEnumerationFacet)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HoldsOneValue(FacetKind kind) =>
        kind is not (FacetKind.Pattern or FacetKind.Enumeration or FacetKind.Assertions or FacetKind.None);

    private static IFacet[] Combine(IReadOnlyList<IFacet>? inherited, IReadOnlyList<IFacet> own)
    {
        var inheritedCount = inherited?.Count ?? 0;
        var all = new IFacet[inheritedCount + own.Count];
        for (var i = 0; i < inheritedCount; i++)
        {
            all[i] = inherited![i];
        }

        for (var i = 0; i < own.Count; i++)
        {
            all[inheritedCount + i] = own[i];
        }

        return all;
    }

    // Datatypes 1.1: anyAtomicType is the root of the atomic types; a schema derives from, lists, or unites its primitive types instead.
    private static bool IsAnyAtomicType(SimpleTypeDefinition type) =>
        string.Equals(type.Name.LocalName, "anyAtomicType", StringComparison.Ordinal)
        && string.Equals(type.Name.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal);

    private static void Report(XsdIssueReporter reporter, DocumentLocation location, string message) =>
        reporter.Report(XsdRuleLookup.Find(XsdRuleCodes.CosStRestricts), location, message);

    private static bool IsIdTypeName(XPathQName name) =>
        string.Equals(name.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal)
        && name.LocalName is "ID" or "IDREF" or "IDREFS" or "NOTATION";

    private static bool IsEntityTypeName(XPathQName name) =>
        string.Equals(name.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal)
        && name.LocalName is "ENTITY" or "ENTITIES";

    private static bool MayReach(
        Func<XPathQName, bool> own,
        XPathQName name,
        SimpleTypeDefinition? baseType,
        SimpleTypeDefinition? itemType,
        IReadOnlyList<SimpleTypeDefinition> memberTypes,
        Func<SimpleTypeDefinition, bool> flag
    )
    {
        if (own(name) || (baseType is not null && flag(baseType)) || (itemType is not null && flag(itemType)))
        {
            return true;
        }

        for (var i = 0; i < memberTypes.Count; i++)
        {
            if (flag(memberTypes[i]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ComputeContainsList(DatatypeVariety variety, IReadOnlyList<SimpleTypeDefinition> memberTypes)
    {
        if (variety == DatatypeVariety.List)
        {
            return true;
        }

        for (var i = 0; i < memberTypes.Count; i++)
        {
            if (memberTypes[i].ContainsList)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ComputeInvolvesQName(
        XPathQName name,
        DatatypeVariety variety,
        SimpleTypeDefinition? baseType,
        SimpleTypeDefinition? itemType,
        IReadOnlyList<SimpleTypeDefinition> memberTypes
    )
    {
        switch (variety)
        {
            case DatatypeVariety.List:
                return itemType is { InvolvesQName: true };
            case DatatypeVariety.Union:
                for (var i = 0; i < memberTypes.Count; i++)
                {
                    if (memberTypes[i].InvolvesQName)
                    {
                        return true;
                    }
                }

                return false;
            default:
                return baseType is { } parent
                    ? parent.InvolvesQName
                    : string.Equals(name.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal)
                        && name.LocalName is "QName" or "NOTATION";
        }
    }
}
