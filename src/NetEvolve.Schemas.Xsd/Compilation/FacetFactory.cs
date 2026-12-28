namespace NetEvolve.Schemas.Xsd.Compilation;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Binary;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Ordered;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Pattern;
using NetEvolve.Schemas.Xml.Datatypes.Numeric;
using NetEvolve.Schemas.Xml.Datatypes.PrecisionDecimal;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.Xml.Regex.Parsing;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.SimpleTypes.Checks;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;

/// <summary>
/// Turns the facets of a restriction step, which the facet check has validated, into the facet objects of the datatype contract
/// that the new simple type definition carries.
/// </summary>
/// <remarks>
/// Limitations: the <c>enumeration</c> facet is carried for string-like bases (including anyURI) and for the ordered families (decimal, integer, float,
/// double, duration, date and time, boolean, binary) and for <c>QName</c> and <c>NOTATION</c> (as a <see cref="QNameEnumerationFacet"/> over the names resolved at the facet element, which the validator evaluates after it resolved the prefixes of an instance value); a list carries it when its item type is one of the carried
/// families and compares item by item, a list of any other item type is not evaluated; a union carries it and compares in the value space of the
/// member that accepts the value and across members that share a value space (integer and decimal), with the limits of <see cref="UnionEnumerationFacet"/> for members that are not ordered, and without the own facets of a member that is a list or a union or a restriction of anyURI when it chooses the member that accepts a value; the
/// <c>assertion</c> facets (XSD 1.1, XSD-78) are not carried here, they are collected separately; a length of a binary type is carried
/// by the binary length facet only when the base is a built-in type of that family. A facet that does not parse is left out, which
/// can only follow an issue that the check has reported.
/// </remarks>
internal static class FacetFactory
{
    /// <summary>Creates the facet objects of one restriction step.</summary>
    /// <param name="baseType">The resolved base type.</param>
    /// <param name="step">The facets of the step in document order.</param>
    /// <param name="version">The XSD version.</param>
    /// <returns>The facets in document order, the patterns of the step combined into one facet at the first pattern.</returns>
    internal static IReadOnlyList<IFacet> Create(
        IXsdComponent baseType,
        IReadOnlyList<FacetDeclaration> step,
        XsdVersion version
    )
    {
        ArgumentNullException.ThrowIfNull(baseType);

        return Create(step, FacetBase.Resolve(baseType, version), version, null);
    }

    /// <summary>Creates the facet objects of one restriction step from a base description that the caller has already resolved.</summary>
    /// <param name="step">The facets of the step in document order.</param>
    /// <param name="facts">The description of the base type, as <see cref="FacetBase.Resolve"/> returned it.</param>
    /// <param name="version">The XSD version.</param>
    /// <param name="compiledPattern">The facet that the check compiled from the patterns of the step, or <see langword="null"/>.</param>
    /// <param name="patternLimits">The limits of the pattern parser, or <see langword="null"/> for the default.</param>
    /// <param name="unprefixedQNameWithoutNamespace">Whether an unprefixed name of a QName or NOTATION enumeration is in no namespace (switch <c>EnumerateUnprefixedQNameWithoutNamespace</c>).</param>
    /// <returns>The facets in document order, the patterns of the step combined into one facet at the first pattern.</returns>
    internal static IReadOnlyList<IFacet> Create(
        IReadOnlyList<FacetDeclaration> step,
        FacetBase? facts,
        XsdVersion version,
        IFacet? compiledPattern,
        RegexLimits? patternLimits = null,
        bool unprefixedQNameWithoutNamespace = false
    )
    {
        ArgumentNullException.ThrowIfNull(step);

        var facets = new List<IFacet>(step.Count);
        var patterns = new List<string>();
        var enumeration = new List<string>();
        var enumerated = new List<FacetDeclaration>();
        var patternSlot = -1;
        var enumerationSlot = -1;
        for (var i = 0; i < step.Count; i++)
        {
            var declaration = step[i];
            switch (declaration.Kind)
            {
                case FacetKind.Pattern:
                    patternSlot = Slot(patternSlot, patterns.Count, facets);
                    patterns.Add(declaration.Value);
                    break;
                case FacetKind.Enumeration:
                    enumerationSlot = Slot(enumerationSlot, enumeration.Count, facets);
                    enumeration.Add(declaration.Value);
                    enumerated.Add(declaration);
                    break;
                default:
                    AddFacet(facets, declaration, facts);
                    break;
            }
        }

        // A DotNetPatternFacet covers every pattern of the step, a PatternFacet of the check only a single one.
        if (compiledPattern is not null && (patterns.Count == 1 || compiledPattern is DotNetPatternFacet))
        {
            facets[patternSlot] = compiledPattern;
        }
        else if (
            patterns.Count > 0
            && PatternFacet.TryCreate(patterns, version, null, out var pattern, out _, patternLimits)
        )
        {
            facets[patternSlot] = pattern!;
        }

        if (enumeration.Count > 0 && facts is { Variety: DatatypeVariety.Atomic })
        {
            facets[enumerationSlot] =
                facts.Primitive is PrimitiveKind.StringType or PrimitiveKind.AnyUri
                    ? new LexicalEnumerationFacet(
                        Normalized(
                            enumeration,
                            facts.CoreSet(default).WhiteSpace.GetValueOrDefault(WhitespaceMode.Preserve)
                        )
                    )
                : facts.Primitive is PrimitiveKind.QName or PrimitiveKind.Notation
                    ? QNameEnumeration(enumerated, unprefixedQNameWithoutNamespace)!
                : Enumeration(enumeration, facts.Descriptor)!;
        }

        if (enumeration.Count > 0 && facts is { Variety: DatatypeVariety.List, Item: { } item })
        {
            facets[enumerationSlot] = ListEnumeration(enumeration, item)!;
        }

        if (enumeration.Count > 0 && facts is { Variety: DatatypeVariety.Union })
        {
            facets[enumerationSlot] = UnionOf(facts) is { } union
                ? new UnionEnumerationFacet(union, enumeration)
                : null!;
        }

        _ = facets.RemoveAll(static facet => facet is null);
        return facets;
    }

    // The listed values are values of the base value space, which the instance text reaches after the white space handling of the base.
    private static List<string> Normalized(List<string> values, WhitespaceMode mode)
    {
        if (mode == WhitespaceMode.Preserve)
        {
            return values;
        }

        var result = new List<string>(values.Count);
        foreach (var value in values)
        {
            var normalized = WhitespaceNormalizer.Apply(value.AsSpan(), mode, out var rented);
            try
            {
                result.Add(normalized.ToString());
            }
            finally
            {
                rented?.Dispose();
            }
        }

        return result;
    }

    // A union definition is described by the datatypes of its members; a member that is a list or a union definition is described by its item or
    // member types, without the facets that the definition adds.
    private static UnionDescriptor? UnionOf(FacetBase facts) =>
        facts.Members.Count == 0 ? null : new UnionDescriptor("union", Describe(facts.Members));

    private static IDatatypeDescriptor[] Describe(IReadOnlyList<SimpleTypeDefinition> types) =>
        Describe(types, new Dictionary<SimpleTypeDefinition, IDatatypeDescriptor>());

    // A definition that several unions share is described once: the memo keeps the work linear in the number of distinct types.
    private static IDatatypeDescriptor[] Describe(
        IReadOnlyList<SimpleTypeDefinition> types,
        Dictionary<SimpleTypeDefinition, IDatatypeDescriptor> described
    )
    {
        var descriptors = new IDatatypeDescriptor[types.Count];
        for (var i = 0; i < descriptors.Length; i++)
        {
            var type = types[i];
            if (type.ValueDescriptor is { } own)
            {
                descriptors[i] = own;
            }
            else if (!described.TryGetValue(type, out var known))
            {
                known = type is { Variety: DatatypeVariety.List, ItemType: { } item }
                    ? new ListDescriptor("list", Describe([item], described)[0])
                    : new UnionDescriptor("union", Describe(type.MemberTypes, described));
                described.Add(type, known);
                descriptors[i] = known;
            }
            else
            {
                descriptors[i] = known;
            }
        }

        return descriptors;
    }

    // A slot holds the place of a facet that is built from every declaration of its kind once the step is read.
    private static int Slot(int slot, int count, List<IFacet> facets)
    {
        if (count > 0)
        {
            return slot;
        }

        facets.Add(null!);
        return facets.Count - 1;
    }

    private static void AddFacet(List<IFacet> facets, FacetDeclaration declaration, FacetBase? facts)
    {
        var facet = declaration.Kind switch
        {
            FacetKind.WhiteSpace => WhiteSpace(declaration.Value),
            FacetKind.Length or FacetKind.MinLength or FacetKind.MaxLength => Length(declaration, facts),
            FacetKind.TotalDigits or FacetKind.FractionDigits => Digits(declaration, facts),
            FacetKind.MaxScale or FacetKind.MinScale => Scale(declaration, facts),
            FacetKind.MaxInclusive or FacetKind.MaxExclusive or FacetKind.MinExclusive or FacetKind.MinInclusive =>
                Bound(declaration, facts),
            FacetKind.ExplicitTimezone => ExplicitTimezone(declaration.Value, facts),
            _ => (IFacet?)null,
        };
        if (facet is not null)
        {
            facets.Add(facet);
        }
    }

    // Every listed value is a whitespace-separated item sequence; a sequence with an item that does not parse is left out, the check has reported it.
    private static IFacet? ListEnumeration(List<string> values, FacetBase item) =>
        item.Primitive is PrimitiveKind.StringType or PrimitiveKind.AnyUri
            ? new ListLexicalEnumerationFacet(values)
            : item.Descriptor switch
            {
                IDatatypeDescriptor<XsdDecimal> t => ListEnumeration(values, t),
                IDatatypeDescriptor<XsdPrecisionDecimal> t => ListEnumeration(values, t),
                IDatatypeDescriptor<XsdInteger> t => ListEnumeration(values, t),
                IDatatypeDescriptor<float> t => ListEnumeration(values, t),
                IDatatypeDescriptor<double> t => ListEnumeration(values, t),
                IDatatypeDescriptor<XsdDuration> t => ListEnumeration(values, t),
                IDatatypeDescriptor<XsdDateTime> t => ListEnumeration(values, t),
                IDatatypeDescriptor<XsdBigDuration> t => ListEnumeration(values, t),
                IDatatypeDescriptor<XsdBigDateTime> t => ListEnumeration(values, t),
                IDatatypeDescriptor<bool> t => ListEnumeration(values, t),
                _ => null,
            };

    private static ListEnumerationFacet<TValue>? ListEnumeration<TValue>(
        List<string> values,
        IDatatypeDescriptor<TValue> type
    )
    {
        var sequences = new List<TValue[]>(values.Count);
        foreach (var value in values)
        {
            var items = new List<TValue>();
            var cursor = new XsdListCursor(new TextRange(0, value.Length));
            var valid = true;
            while (valid && cursor.TryNext(value.AsSpan(), out var range))
            {
                var result = type.Parse(range.Slice(value.AsSpan()));
                valid = result.Success;
                if (valid)
                {
                    items.Add(result.Value);
                }
            }

            if (valid)
            {
                sequences.Add([.. items]);
            }
        }

        return sequences.Count == 0 ? null : new ListEnumerationFacet<TValue>(type, sequences);
    }

    // The listed names are resolved with the namespace declarations in scope at their facet elements; a name that does not resolve is left out, the check has reported it where it can.
    private static QNameEnumerationFacet? QNameEnumeration(
        List<FacetDeclaration> declarations,
        bool unprefixedWithoutNamespace
    )
    {
        var names = new List<XsdQName>(declarations.Count);
        foreach (var declaration in declarations)
        {
            if (QNameLiteral.TryResolve(declaration, out var name, unprefixedWithoutNamespace))
            {
                names.Add(name);
            }
        }

        return names.Count == 0 ? null : new QNameEnumerationFacet(names);
    }

    private static IFacet? Enumeration(List<string> values, IDatatypeDescriptor? type) =>
        type switch
        {
            IDatatypeDescriptor<XsdDecimal> t => Enumeration(values, t),
            IDatatypeDescriptor<XsdPrecisionDecimal> t => Enumeration(values, t),
            IDatatypeDescriptor<XsdInteger> t => Enumeration(values, t),
            IDatatypeDescriptor<float> t => Enumeration(values, t),
            IDatatypeDescriptor<double> t => Enumeration(values, t),
            IDatatypeDescriptor<XsdDuration> t => Enumeration(values, t),
            IDatatypeDescriptor<XsdDateTime> t => Enumeration(values, t),
            IDatatypeDescriptor<XsdBigDuration> t => Enumeration(values, t),
            IDatatypeDescriptor<XsdBigDateTime> t => Enumeration(values, t),
            IDatatypeDescriptor<bool> t => Enumeration(values, t),
            IDatatypeDescriptor<XsdBinary> t => Enumeration(values, t),
            _ => null,
        };

    // A value that does not parse is left out; the facet check has reported it.
    private static EnumerationFacet<TValue>? Enumeration<TValue>(List<string> values, IDatatypeDescriptor<TValue> type)
    {
        var parsed = new List<TValue>(values.Count);
        foreach (var value in values)
        {
            var result = type.Parse(value.AsSpan());
            if (result.Success)
            {
                parsed.Add(result.Value);
            }
        }

        return parsed.Count == 0 ? null : new EnumerationFacet<TValue>(type, parsed);
    }

    private static IFacet? ExplicitTimezone(string value, FacetBase? facts)
    {
        ExplicitTimezoneMode? mode = value switch
        {
            "required" => ExplicitTimezoneMode.Required,
            "prohibited" => ExplicitTimezoneMode.Prohibited,
            "optional" => ExplicitTimezoneMode.Optional,
            _ => null,
        };
        if (mode is not { } stated)
        {
            return null;
        }

        return facts?.Descriptor is IDatatypeDescriptor<XsdBigDateTime>
            ? new BigExplicitTimezoneFacet(stated)
            : new ExplicitTimezoneFacet(stated);
    }

    private static WhiteSpaceFacet? WhiteSpace(string value) =>
        value switch
        {
            "preserve" => new WhiteSpaceFacet(WhitespaceMode.Preserve),
            "replace" => new WhiteSpaceFacet(WhitespaceMode.Replace),
            "collapse" => new WhiteSpaceFacet(WhitespaceMode.Collapse),
            _ => null,
        };

    // The facet check has accepted the lexical form of a nonNegativeInteger: surrounding white space (collapsed), a leading plus, and a
    // minus sign before zeros are part of it.
    private static bool TryInt(string value, out int number)
    {
        number = 0;
        var text = value.Trim(' ', '\t', '\r', '\n');
        var start = text.Length > 0 && text[0] is '+' or '-' ? 1 : 0;
        if (text.Length == start)
        {
            return false;
        }

        var negative = start == 1 && text[0] == '-';
        var overflow = false;
        for (var i = start; i < text.Length; i++)
        {
            var c = text[i];
            if (c is < '0' or > '9' || (negative && c != '0'))
            {
                return false;
            }

            // A value beyond the range of an int still is a non-negative integer when it is all digits: it clamps.
            if (!overflow)
            {
                var next = (number * 10L) + (c - '0');
                overflow = next > int.MaxValue;
                number = overflow ? int.MaxValue : (int)next;
            }
        }

        return true;
    }

    private static IFacet? Length(FacetDeclaration declaration, FacetBase? facts)
    {
        if (facts is null || !TryInt(declaration.Value, out var value))
        {
            return null;
        }

        if (facts.Primitive is PrimitiveKind.HexBinary or PrimitiveKind.Base64Binary)
        {
            var encoding = facts.Primitive == PrimitiveKind.HexBinary ? BinaryKind.HexBinary : BinaryKind.Base64Binary;
            return declaration.Kind switch
            {
                FacetKind.Length => BinaryLengthFacet.Length(value, encoding),
                FacetKind.MinLength => BinaryLengthFacet.MinLength(value, encoding),
                _ => BinaryLengthFacet.MaxLength(value, encoding),
            };
        }

        var unit = facts.Variety == DatatypeVariety.List ? LengthUnit.Items : LengthUnit.Characters;
        return declaration.Kind switch
        {
            FacetKind.Length => LengthFacet.Length(value, unit),
            FacetKind.MinLength => LengthFacet.MinLength(value, unit),
            _ => LengthFacet.MaxLength(value, unit),
        };
    }

    private static IFacet? Scale(FacetDeclaration declaration, FacetBase? facts)
    {
        if (facts?.Descriptor is not IDatatypeDescriptor<XsdPrecisionDecimal>)
        {
            return null;
        }

        // The check has accepted an xs:integer: the sign, if any, comes first, and a value beyond the int range clamps.
        var text = declaration.Value.Trim(' ', '\t', '\r', '\n');
        var negative = text.Length > 0 && text[0] == '-';
        if (!TryInt(negative ? text.Substring(1) : text, out var magnitude))
        {
            return null;
        }

        var value = negative ? -magnitude : magnitude;
        return declaration.Kind == FacetKind.MaxScale ? new MaxScaleFacet(value) : new MinScaleFacet(value);
    }

    private static IFacet? Digits(FacetDeclaration declaration, FacetBase? facts)
    {
        if (
            facts?.Descriptor
                is not (
                    IDatatypeDescriptor<XsdDecimal>
                    or IDatatypeDescriptor<XsdInteger>
                    or IDatatypeDescriptor<XsdPrecisionDecimal>
                )
            || !TryInt(declaration.Value, out var value)
        )
        {
            return null;
        }

        if (declaration.Kind == FacetKind.TotalDigits)
        {
            return value > 0 ? new TotalDigitsFacet(value) : null;
        }

        return facts.Descriptor is IDatatypeDescriptor<XsdPrecisionDecimal> ? null : new FractionDigitsFacet(value);
    }

    private static IFacet? Bound(FacetDeclaration declaration, FacetBase? facts) =>
        facts?.Descriptor switch
        {
            IDatatypeDescriptor<XsdDecimal> type => Bound(declaration, type),
            IDatatypeDescriptor<XsdPrecisionDecimal> type => Bound(declaration, type),
            IDatatypeDescriptor<XsdInteger> type => Bound(declaration, type),
            IDatatypeDescriptor<float> type => Bound(declaration, type),
            IDatatypeDescriptor<double> type => Bound(declaration, type),
            IDatatypeDescriptor<XsdDuration> type => Bound(declaration, type),
            IDatatypeDescriptor<XsdDateTime> type => Bound(declaration, type),
            IDatatypeDescriptor<XsdBigDuration> type => Bound(declaration, type),
            IDatatypeDescriptor<XsdBigDateTime> type => Bound(declaration, type),
            _ => null,
        };

    private static BoundFacet<TValue>? Bound<TValue>(FacetDeclaration declaration, IDatatypeDescriptor<TValue> type)
        where TValue : struct
    {
        var parsed = type.Parse(declaration.Value.AsSpan());
        return parsed.Success ? new BoundFacet<TValue>(declaration.Kind, type, parsed.Value) : null;
    }
}
