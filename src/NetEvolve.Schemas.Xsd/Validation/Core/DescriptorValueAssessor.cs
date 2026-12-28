namespace NetEvolve.Schemas.Xsd.Validation.Core;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.SchemaDocuments;
using NetEvolve.Schemas.Xsd.SimpleTypes.Checks;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using DatatypeResult = NetEvolve.Schemas.Xml.Datatypes.Contracts.ValidationResult;

/// <summary>
/// The default <see cref="ISimpleValueAssessor"/>: it validates through the datatype descriptors of the Xml package.
/// </summary>
/// <remarks>
/// The facets a <see cref="SimpleTypeDefinition"/> adds are evaluated by its compiled validator; lists are assessed item by item
/// and unions by their first accepting member, then against their own facets. Limitations: a definition that wraps an unknown
/// datatype is accepted, and the facets that the validator cannot compile are not evaluated (see <see cref="SimpleTypeValidator"/>).
/// </remarks>
internal sealed class DescriptorValueAssessor : ISimpleValueAssessor
{
    private readonly Dictionary<string, IDatatypeDescriptor> _builtIns = new(StringComparer.Ordinal);

    internal DescriptorValueAssessor(XsdVersion version, bool unboundedTemporal = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)version, (int)XsdVersion.V10);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)version, (int)XsdVersion.V11);

        UnboundedTemporal = unboundedTemporal;
        var types = XsdBuiltInTypes.For(version, unboundedTemporal);
        for (var i = 0; i < types.Count; i++)
        {
            if (types[i] is XsdBuiltInType { Descriptor: { } descriptor } builtIn)
            {
                _builtIns[builtIn.Name.LocalName] = descriptor;
            }
        }
    }

    /// <summary>Gets a value indicating whether the built-in temporal types are the big ones.</summary>
    internal bool UnboundedTemporal { get; }

    /// <inheritdoc />
    public DatatypeResult Assess(IXsdComponent simpleType, ReadOnlySpan<char> lexical, out int memberIndex)
    {
        ArgumentNullException.ThrowIfNull(simpleType);

        HashSet<SimpleTypeDefinition>? rejected = null;
        return Assess(simpleType, lexical, out memberIndex, ref rejected);
    }

    // The rejected set holds the definitions that did not accept this lexical form already, so a member that several unions share is assessed
    // once per call; it is created on demand and belongs to one lexical form.
    private DatatypeResult Assess(
        IXsdComponent simpleType,
        ReadOnlySpan<char> lexical,
        out int memberIndex,
        ref HashSet<SimpleTypeDefinition>? rejected
    )
    {
        memberIndex = -1;
        switch (simpleType)
        {
            case XsdBuiltInType { Descriptor: { } descriptor }:
                return descriptor.Validate(lexical);
            case SimpleTypeDefinition definition:
                return AssessDefinition(definition, lexical, out memberIndex, ref rejected);
            default:
                return DatatypeResult.Valid;
        }
    }

    private DatatypeResult AssessDefinition(
        SimpleTypeDefinition definition,
        ReadOnlySpan<char> lexical,
        out int memberIndex,
        ref HashSet<SimpleTypeDefinition>? rejected
    )
    {
        memberIndex = -1;
        switch (definition.Variety)
        {
            case DatatypeVariety.List:
                return AssessOwn(definition, lexical, AssessList(definition.ItemType, lexical));
            case DatatypeVariety.Union:
                var union = AssessUnion(definition, lexical, out memberIndex, ref rejected);
                var own =
                    union.IsValid && memberIndex >= 0
                        ? AssessUnionOwn(definition, lexical, WhiteSpaceOf(definition.MemberTypes[memberIndex]))
                        : AssessOwn(definition, lexical, union);
                memberIndex = own.IsValid ? memberIndex : -1;
                return own;
            default:
                return AssessRestriction(definition, lexical, out memberIndex, ref rejected);
        }
    }

    // Walks down the chain of restrictions with a loop, so the depth of a schema does not become the depth of the stack, then applies the
    // validators of the levels that were passed from the deepest one up.
    private DatatypeResult AssessRestriction(
        SimpleTypeDefinition definition,
        ReadOnlySpan<char> lexical,
        out int memberIndex,
        ref HashSet<SimpleTypeDefinition>? rejected
    )
    {
        memberIndex = -1;
        List<SimpleTypeDefinition>? pending = null;
        var current = definition;
        DatatypeResult result;
        while (true)
        {
            if (current.Validator is { IsComplete: true } complete)
            {
                result = complete.Validate(lexical);
                break;
            }

            if (current.Validator is not null)
            {
                (pending ??= []).Add(current);
            }

            if (current.BaseType is not { } baseType)
            {
                result =
                    string.Equals(current.Name.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal)
                    && _builtIns.TryGetValue(current.Name.LocalName, out var descriptor)
                        ? descriptor.Validate(lexical)
                        : DatatypeResult.Valid;
                break;
            }

            if (baseType.Variety is DatatypeVariety.List or DatatypeVariety.Union)
            {
                result = AssessDefinition(baseType, lexical, out memberIndex, ref rejected);
                break;
            }

            current = baseType;
        }

        if (pending is not null)
        {
            for (var i = pending.Count - 1; i >= 0 && result.IsValid; i--)
            {
                result = pending[i].Validator!.Validate(lexical);
            }
        }

        return result;
    }

    private static DatatypeResult AssessOwn(
        SimpleTypeDefinition definition,
        ReadOnlySpan<char> lexical,
        DatatypeResult assessed
    ) => assessed.IsValid && definition.Validator is { } validator ? validator.Validate(lexical) : assessed;

    // The facets of a union run over the value that the whiteSpace of the accepting member produces (Datatypes 1.1 sections 4.1.2.3 and 4.3.4).
    private static DatatypeResult AssessUnionOwn(
        SimpleTypeDefinition definition,
        ReadOnlySpan<char> lexical,
        WhitespaceMode mode
    )
    {
        if (definition.Validator is not { } validator || WhitespaceNormalizer.IsNormalized(lexical, mode))
        {
            return AssessOwn(definition, lexical, DatatypeResult.Valid);
        }

        var buffer = new char[lexical.Length];
        return validator.Validate(buffer.AsSpan(0, WhitespaceNormalizer.Normalize(lexical, mode, buffer)));
    }

    // ponytail: a nested union member counts as preserve, so its own accepting member is not consulted.
    internal static WhitespaceMode WhiteSpaceOf(SimpleTypeDefinition member)
    {
        if (member.Variety == DatatypeVariety.Union)
        {
            return WhitespaceMode.Preserve;
        }

        var mode = member.Variety == DatatypeVariety.List ? WhitespaceMode.Collapse : (WhitespaceMode?)null;
        for (var i = 0; i < member.Facets.Count; i++)
        {
            if (member.Facets[i] is WhiteSpaceFacet space)
            {
                mode = space.Mode;
            }
        }

        return mode
            ?? member.Root.Name.LocalName switch
            {
                "string" => WhitespaceMode.Preserve,
                "normalizedString" => WhitespaceMode.Replace,
                _ => WhitespaceMode.Collapse,
            };
    }

    private DatatypeResult AssessList(SimpleTypeDefinition? itemType, ReadOnlySpan<char> lexical)
    {
        if (itemType is null)
        {
            return DatatypeResult.Valid;
        }

        var cursor = new XsdListCursor(new TextRange(0, lexical.Length));
        while (cursor.TryNext(lexical, out var item))
        {
            if (!Assess(itemType, lexical.Slice(item.Offset, item.Length), out _).IsValid)
            {
                return DatatypeResult.Invalid(DatatypeError.InvalidListItem, FacetKind.None, item.Offset);
            }
        }

        return DatatypeResult.Valid;
    }

    private DatatypeResult AssessUnion(
        SimpleTypeDefinition union,
        ReadOnlySpan<char> lexical,
        out int memberIndex,
        ref HashSet<SimpleTypeDefinition>? rejected
    )
    {
        for (var i = 0; i < union.MemberTypes.Count; i++)
        {
            var member = union.MemberTypes[i];
            if (rejected is not null && rejected.Contains(member))
            {
                continue;
            }

            if (Assess(member, lexical, out _, ref rejected).IsValid)
            {
                memberIndex = i;
                return DatatypeResult.Valid;
            }

            _ = (rejected ??= []).Add(member);
        }

        memberIndex = -1;
        return DatatypeResult.Invalid(DatatypeError.NoUnionMember, FacetKind.None, 0);
    }
}
