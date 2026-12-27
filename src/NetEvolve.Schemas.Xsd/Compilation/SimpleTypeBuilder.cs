namespace NetEvolve.Schemas.Xsd.Compilation;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd;
using NetEvolve.Schemas.Xsd.Assertions.Facet;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.SchemaDocuments;
using NetEvolve.Schemas.Xsd.SimpleTypes.Checks;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using NetEvolve.Schemas.Xsd.SimpleTypes.V11;

/// <summary>
/// Builds simple type definitions from the syntax of a <c>simpleType</c> (Structures 3.14.2): a restriction with its facets, a
/// list, or a union. The base, item, and member types are built first, so a definition may use one that the document declares
/// later; a cycle is reported once and cut.
/// </summary>
/// <remarks>
/// The step of a restriction goes through <see cref="SimpleTypeFacetCheck"/> before the type is created; a type that violates a
/// representation constraint still is built, as an unconstrained restriction of <c>anySimpleType</c>, so later phases see no
/// missing component and report no second error. Limitation: see <see cref="FacetFactory"/> for the facets the definition carries.
/// </remarks>
internal sealed class SimpleTypeBuilder : IComponentBuilder
{
    private const XsdDerivationMethod FinalMethods =
        XsdDerivationMethod.Restriction | XsdDerivationMethod.List | XsdDerivationMethod.Union;

    private readonly BuildContext _context;

    internal SimpleTypeBuilder(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    /// <inheritdoc />
    public XsdComponentKind Kind => XsdComponentKind.SimpleType;

    /// <inheritdoc />
    /// <exception cref="NotSupportedException"><paramref name="element"/> is not the syntax of a top-level <c>simpleType</c> of the build context.</exception>
    public IXsdComponent Build(ISchemaSyntaxElement element, IComponentRegistry registry, XsdIssueReporter reporter)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(reporter);

        return
            element is SchemaSyntaxNode node
            && _context.DefinitionOf(node) is { } definition
            && SyntaxValues.IsSchemaElement(node, "simpleType")
            ? Build(definition)
            : throw new NotSupportedException("Only the syntax of a top-level simpleType can be built.");
    }

    /// <summary>Builds the global simple type of a definition and registers it.</summary>
    /// <param name="definition">The definition.</param>
    /// <returns>The type.</returns>
    internal SimpleTypeDefinition Build(Definition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var node = definition.Node;
        var finalAttribute = node.FindAttribute("final");
        if (
            _context.Version == XsdVersion.V10
            && (_context.Deviations & XsdSystemXmlSchemaDeviations.AllowExtensionInSimpleTypeFinal) == 0
            && finalAttribute is not null
            && SyntaxValues.ContainsToken(finalAttribute, "extension")
        )
        {
            // Structures 1.0 lets the final attribute of a simple type name list, union, and restriction only.
            _context.Report(
                XsdRuleCodes.SrcSimpleType,
                node.Location,
                "The final attribute of a simple type must not name extension in XSD 1.0."
            );
        }

        var final = SyntaxValues.ParseMethods(
            finalAttribute ?? definition.Unit.Root.FindAttribute("finalDefault"),
            // Datatypes 1.1: a simple type can be final for extension too, so a complex type cannot extend it.
            _context.Version == XsdVersion.V10
                ? FinalMethods
                : FinalMethods | XsdDerivationMethod.Extension
        );
        var type = Construct(node, definition.Unit, definition.Name, final);
        _context.Registry.Add(type);
        return type;
    }

    /// <summary>Builds the anonymous simple type of a <c>simpleType</c> child.</summary>
    /// <param name="node">The <c>simpleType</c> element.</param>
    /// <param name="unit">The unit that holds it.</param>
    /// <returns>The type.</returns>
    internal SimpleTypeDefinition BuildAnonymous(SchemaSyntaxNode node, UnitScope unit)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(unit);

        if (node.FindAttribute("name") is not null)
        {
            _context.Report(
                XsdRuleCodes.SrcSimpleType,
                node.Location,
                "A simple type definition that is not a child of schema must not have a name.",
                "src-simple-type.3"
            );
        }

        var type = Construct(node, unit, default, XsdDerivationMethod.None);
        _context.AnonymousTypes.Add(type);
        return type;
    }

    private SimpleTypeDefinition Construct(
        SchemaSyntaxNode node,
        UnitScope unit,
        XPathQName name,
        XsdDerivationMethod final
    )
    {
        SchemaSyntaxNode? content = null;
        var count = 0;
        for (var i = 0; i < node.ChildCount; i++)
        {
            var child = node.GetChildNode(i);
            if (
                SyntaxValues.IsSchemaElement(child, "restriction")
                || SyntaxValues.IsSchemaElement(child, "list")
                || SyntaxValues.IsSchemaElement(child, "union")
            )
            {
                content ??= child;
                count++;
            }
        }

        // The content that is not exactly one of the three is reported with the children of every schema element (SchemaStructure).
        if (count != 1)
        {
            return _context.Placeholder(name, node.Location);
        }

        XPathQName absent;
        var type = content!.Name.LocalName switch
        {
            "restriction" => Restrict(content, node, unit, name, final, out absent),
            "list" => List(content, node, unit, name, final, out absent),
            _ => Union(content, node, unit, name, final, out absent),
        };
        type ??= _context.Placeholder(name, node.Location);

        // A type that depends on an absent one is itself invalid where it is used; only the first name is kept.
        if (absent != default)
        {
            type.AbsentTypeName = absent;
        }

        return type;
    }

    private SimpleTypeDefinition? Restrict(
        SchemaSyntaxNode restriction,
        SchemaSyntaxNode node,
        UnitScope unit,
        XPathQName name,
        XsdDerivationMethod final,
        out XPathQName absent
    )
    {
        absent = default;
        var baseType = ReadType(restriction, unit, "base", out _);
        if (baseType is null)
        {
            return null;
        }

        absent = AbsentOf(baseType);

        if (ReferenceEquals(_context.AsSimple(baseType), _context.AnySimpleType()))
        {
            // Structures 1.0: the base of a simple type restriction is atomic or a primitive type, and anySimpleType is neither.
            // Datatypes 1.1, 3.2.1.3: anySimpleType must not be the base type of a facet-based restriction.
            _context.Report(
                XsdRuleCodes.CosStRestricts,
                restriction.Location,
                "The base type of a restriction must not be anySimpleType."
            );
            return null;
        }

        var step = ReadFacets(restriction);
        var facts = FacetBase.Resolve(baseType, _context.Version);
        var check = SimpleTypeFacetCheck.Check(
            baseType,
            facts,
            _context.FixedOf(baseType),
            step,
            restriction.Location,
            _context.Assessor,
            _context.Version,
            _context.Reporter,
            _context.PatternLimits,
            _context.Deviations
        );
        var timezone = ExplicitTimezoneCheck.Check(
            baseType,
            _context.FixedOf(baseType),
            step,
            _context.Version,
            _context.Reporter,
            out _
        );
        var parent = _context.AsSimple(baseType) ?? baseType;
        var type = SimpleTypeDefinition.Restrict(
            name,
            node.Location,
            final,
            parent,
            FacetFactory.Create(
                step,
                facts,
                _context.Version,
                check.CompiledPattern,
                _context.PatternLimits,
                (_context.Deviations & XsdSystemXmlSchemaDeviations.EnumerateUnprefixedQNameWithoutNamespace) != 0
            ),
            _context.Reporter,
            StatesEnumeration(step)
        );
        if (type is not null)
        {
            type.EnforceQNameLength =
                (_context.Deviations & XsdSystemXmlSchemaDeviations.EnforceLengthFacetsOnQName) != 0;
            _context.SetFixed(type, check.Fixed.Union(timezone.Fixed));
            _context.NoteEnumeration(type, baseType, step);
            NoteNotationValues(restriction, unit, facts);
            NoteAssertions(type, restriction, unit);
        }

        return type;
    }

    /// <summary>Resolves the <c>enumeration</c> values of a restriction of NOTATION, which must name notation declarations (Datatypes 1.0, 3.2.19).</summary>
    /// <param name="restriction">The <c>restriction</c> element.</param>
    /// <param name="unit">The unit that holds it.</param>
    /// <param name="facts">The facets of the base type.</param>
    internal void NoteNotationValues(SchemaSyntaxNode restriction, UnitScope unit, FacetBase? facts)
    {
        ArgumentNullException.ThrowIfNull(restriction);
        ArgumentNullException.ThrowIfNull(unit);

        if (facts is not { Primitive: PrimitiveKind.Notation })
        {
            return;
        }

        for (var i = 0; i < restriction.ChildCount; i++)
        {
            var child = restriction.GetChildNode(i);
            if (KindOf(child) != FacetKind.Enumeration || child.FindAttribute("value") is not { } value)
            {
                continue;
            }

            // Deviation from the standard (RejectUnprefixedNotationEnumeration): System.Xml.Schema does not resolve an unprefixed value
            // through the default namespace.
            if (
                (_context.Deviations & XsdSystemXmlSchemaDeviations.RejectUnprefixedNotationEnumeration) != 0
                && value.AsSpan().IndexOf(':') < 0
            )
            {
                _context.Report(
                    XsdRuleCodes.SrcResolve,
                    child.Location,
                    $"The notation '{value}' is not a QName with a prefix."
                );
            }
            else if (unit.Scope.TryResolve(child, value, out var name))
            {
                _context.NoteNotationValue(name, child.Location);
            }
            else if (value.AsSpan().IndexOf(':') > 0 && value[value.Length - 1] != ':')
            {
                // A malformed value is already an invalid enumeration value of the base type; an undeclared prefix is not.
                _context.Report(
                    XsdRuleCodes.SrcResolve,
                    child.Location,
                    $"The notation '{value}' is not a QName with a declared prefix."
                );
            }
        }
    }

    /// <summary>Keeps the <c>assertion</c> facets of a restriction beside the type it created (XSD 1.1).</summary>
    /// <param name="type">The type.</param>
    /// <param name="restriction">The <c>restriction</c> element.</param>
    /// <param name="unit">The unit that holds it.</param>
    internal void NoteAssertions(SimpleTypeDefinition type, SchemaSyntaxNode restriction, UnitScope unit)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(restriction);
        ArgumentNullException.ThrowIfNull(unit);

        // Strict 1.0 never gets here: the construct gate rejects the assertion element first.
        var assertions = FacetAssertion.Collect(
            restriction,
            unit.Scope,
            _context.Version,
            _context.Reporter,
            _context.Registry.UnboundedTemporal
        );
        if (assertions.Count > 0)
        {
            _context.SimpleTypeAssertions[type] = assertions;
        }
    }

    private SimpleTypeDefinition? List(
        SchemaSyntaxNode list,
        SchemaSyntaxNode node,
        UnitScope unit,
        XPathQName name,
        XsdDerivationMethod final,
        out XPathQName absent
    )
    {
        var item = ReadType(list, unit, "itemType", out absent);
        if (item is not null)
        {
            absent = AbsentOf(item);
        }

        return item is null
            ? null
            : SimpleTypeDefinition.List(
                name,
                node.Location,
                final,
                _context.AsSimple(item) ?? item,
                [],
                _context.Reporter
            );
    }

    private SimpleTypeDefinition? Union(
        SchemaSyntaxNode union,
        SchemaSyntaxNode node,
        UnitScope unit,
        XPathQName name,
        XsdDerivationMethod final,
        out XPathQName absent
    )
    {
        absent = default;
        var members = new List<IXsdComponent>();
        var failed = false;
        var memberTypes = union.FindAttribute("memberTypes");
        if (memberTypes is not null)
        {
            foreach (var lexical in SyntaxValues.Split(memberTypes))
            {
                if (
                    unit.Scope.TryResolve(union, lexical, out var memberName)
                    && _context.IsCircularUnionMember(name, memberName)
                )
                {
                    ExpandCircularMember(memberName, members, [name]);
                    continue;
                }

                var member = _context.ResolveTolerant(union, unit, lexical, union.Location, out var missing);
                if (member is null)
                {
                    failed = true;
                    Keep(ref absent, missing);
                }
                else
                {
                    RejectSpecialMember(union, member);
                    Keep(ref absent, AbsentOf(member));
                    members.Add(_context.AsSimple(member) ?? member);
                }
            }
        }

        var anonymous = 0;
        for (var i = 0; i < union.ChildCount; i++)
        {
            var child = union.GetChildNode(i);
            if (SyntaxValues.IsSchemaElement(child, "simpleType"))
            {
                var inline = BuildAnonymous(child, unit);
                Keep(ref absent, inline.AbsentTypeName);
                members.Add(inline);
                anonymous++;
            }
        }

        // The document parser reports a union without a memberTypes attribute and without simpleType children (src-union-memberTypes-or-simpleTypes).
        if (memberTypes is null && anonymous == 0)
        {
            return null;
        }

        if (!failed && members.Count == 0)
        {
            // Structures 1.0 (4.1.3) and 1.1 (src-simple-type, clause 4) require a non-empty memberTypes list or a simpleType child.
            _context.Report(
                XsdRuleCodes.SrcUnionMemberTypesOrSimpleTypes,
                union.Location,
                "A union has a non-empty 'memberTypes' attribute or 'simpleType' children."
            );
            return null;
        }

        return failed ? null : SimpleTypeDefinition.Union(name, node.Location, final, members, [], _context.Reporter);
    }

    // Datatypes 1.1, 2.4.1.3: no special datatype (anySimpleType, anyAtomicType) may be a member of a union; Structures 1.0 allows it.
    private void RejectSpecialMember(SchemaSyntaxNode union, IXsdComponent member)
    {
        if (
            _context.Version == XsdVersion.V11
            && _context.AsSimple(member) is { Name: { LocalName: "anySimpleType" or "anyAtomicType" } name }
            && string.Equals(name.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal)
        )
        {
            _context.Report(
                XsdRuleCodes.CosStRestricts,
                union.Location,
                "A special datatype must not be a member type of a union in XSD 1.1."
            );
        }
    }

    // A member that closes a union-only cycle is replaced by the members of the union it names, followed through the unions that are
    // still on the path of the build: the value space of a union that contains itself is the least fixed point, so the member that leads
    // back to a union already visited adds nothing.
    // The walk runs on an explicit stack of enumerators, so a cycle of N unions does not need N frames of the call stack.
    private void ExpandCircularMember(XPathQName memberName, List<IXsdComponent> members, HashSet<XPathQName> visited)
    {
        var stack = new Stack<IEnumerator<XPathQName>>();
        PushExpansion(memberName, members, visited, stack);
        while (stack.Count > 0)
        {
            var top = stack.Peek();
            if (top.MoveNext())
            {
                PushExpansion(top.Current, members, visited, stack);
            }
            else
            {
                _ = stack.Pop();
                top.Dispose();
            }
        }
    }

    private void PushExpansion(
        XPathQName memberName,
        List<IXsdComponent> members,
        HashSet<XPathQName> visited,
        Stack<IEnumerator<XPathQName>> stack
    )
    {
        if (visited.Add(memberName) && _context.TryGetTypeDefinition(memberName, out var circular))
        {
            stack.Push(ExpandMembers(circular, members).GetEnumerator());
        }
    }

    // Adds the members of the unions of a type and yields the names of the unions on the path that have to be expanded in turn.
    private IEnumerable<XPathQName> ExpandMembers(Definition circular, List<IXsdComponent> members)
    {
        for (var i = 0; i < circular.Node.ChildCount; i++)
        {
            var union = circular.Node.GetChildNode(i);
            if (!SyntaxValues.IsSchemaElement(union, "union"))
            {
                continue;
            }

            foreach (var lexical in SyntaxValues.Split(union.FindAttribute("memberTypes") ?? string.Empty))
            {
                if (
                    circular.Unit.Scope.TryResolve(union, lexical, out var name)
                    && _context.TryGetTypeDefinition(name, out var onPath)
                    && onPath.IsBuilding
                )
                {
                    yield return name;
                    continue;
                }

                var member = _context.ResolveType(union, circular.Unit, lexical, union.Location);
                if (member is not null)
                {
                    members.Add(_context.AsSimple(member) ?? member);
                }
            }

            for (var j = 0; j < union.ChildCount; j++)
            {
                if (SyntaxValues.IsSchemaElement(union.GetChildNode(j), "simpleType"))
                {
                    members.Add(BuildAnonymous(union.GetChildNode(j), circular.Unit));
                }
            }
        }
    }

    // The base of a restriction, the item type of a list: a QName attribute or an anonymous simpleType child, never both.
    private IXsdComponent? ReadType(SchemaSyntaxNode parent, UnitScope unit, string attribute, out XPathQName absent)
    {
        absent = default;
        var lexical = parent.FindAttribute(attribute);
        var inline = SyntaxValues.FindChild(parent, "simpleType");
        // The document parser reports a choice that is not made exactly once (src-restriction-base-or-simpleType, src-list-itemType-or-simpleType).
        if ((lexical is null) == (inline is null))
        {
            return null;
        }

        if (lexical is null)
        {
            return BuildAnonymous(inline!, unit);
        }

        return attribute == "itemType"
            ? _context.ResolveTolerant(parent, unit, lexical, parent.Location, out absent)
            : _context.ResolveType(parent, unit, lexical, parent.Location);
    }

    private static XPathQName AbsentOf(IXsdComponent type) =>
        type is SimpleTypeDefinition simple ? simple.AbsentTypeName : default;

    private static void Keep(ref XPathQName absent, XPathQName candidate)
    {
        if (absent == default)
        {
            absent = candidate;
        }
    }

    // Whether the step of a restriction states an enumeration facet.
    internal static bool StatesEnumeration(List<FacetDeclaration> step)
    {
        for (var i = 0; i < step.Count; i++)
        {
            if (step[i].Kind == FacetKind.Enumeration)
            {
                return true;
            }
        }

        return false;
    }

    internal List<FacetDeclaration> ReadFacets(SchemaSyntaxNode restriction)
    {
        ArgumentNullException.ThrowIfNull(restriction);

        var step = new List<FacetDeclaration>();
        var seen = new HashSet<FacetKind>();
        for (var i = 0; i < restriction.ChildCount; i++)
        {
            var child = restriction.GetChildNode(i);
            var kind = KindOf(child);
            if (kind == FacetKind.None)
            {
                continue;
            }

            var value = child.FindAttribute("value");
            if (value is null)
            {
                _context.Report(
                    XsdRuleCodes.SrcSingleFacetValue,
                    child.Location,
                    "A facet must have a value attribute.",
                    "src-single-facet-value"
                );
                continue;
            }

            if (kind is not (FacetKind.Pattern or FacetKind.Enumeration) && !seen.Add(kind))
            {
                _context.Report(
                    XsdRuleCodes.SrcSingleFacetValue,
                    child.Location,
                    $"A restriction must not state the {child.Name.LocalName} facet twice.",
                    "src-single-facet-value"
                );
                continue;
            }

            step.Add(
                new FacetDeclaration(
                    kind,
                    value,
                    child.Location,
                    SyntaxValues.IsTrue(child.FindAttribute("fixed")),
                    child
                )
            );
        }

        return step;
    }

    private static FacetKind KindOf(SchemaSyntaxNode node) =>
        !string.Equals(node.Name.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal)
            ? FacetKind.None
            : node.Name.LocalName switch
            {
                "length" => FacetKind.Length,
                "minLength" => FacetKind.MinLength,
                "maxLength" => FacetKind.MaxLength,
                "pattern" => FacetKind.Pattern,
                "enumeration" => FacetKind.Enumeration,
                "whiteSpace" => FacetKind.WhiteSpace,
                "maxInclusive" => FacetKind.MaxInclusive,
                "maxExclusive" => FacetKind.MaxExclusive,
                "minExclusive" => FacetKind.MinExclusive,
                "minInclusive" => FacetKind.MinInclusive,
                "totalDigits" => FacetKind.TotalDigits,
                "fractionDigits" => FacetKind.FractionDigits,
                "explicitTimezone" => FacetKind.ExplicitTimezone,
                "maxScale" => FacetKind.MaxScale,
                "minScale" => FacetKind.MinScale,
                _ => FacetKind.None,
            };
}
