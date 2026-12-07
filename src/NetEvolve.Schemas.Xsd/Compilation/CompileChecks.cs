namespace NetEvolve.Schemas.Xsd.Compilation;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Attributes.Declarations;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Composition;
using NetEvolve.Schemas.Xsd.ContentModels.AllGroups11;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Declarations11;
using NetEvolve.Schemas.Xsd.Derivation.Particles10;
using NetEvolve.Schemas.Xsd.Derivation.Subsumption11;
using NetEvolve.Schemas.Xsd.Derivation.Types;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.SimpleTypes.Checks;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using NetEvolve.Schemas.Xsd.Substitution;
using NetEvolve.Schemas.Xsd.TypeAlternatives;
using NetEvolve.Schemas.Xsd.Versioning.Rules10;

/// <summary>
/// The constraint checks of the pipeline that need resolved components (Structures 5.1): the derivation of every complex type,
/// the value constraints, the limits of the <c>all</c> group, the consistency of the element declarations of a content model,
/// the attributes of type <c>ID</c>, and the restriction of a content particle in XSD 1.0. The simple type facets are checked while
/// the types are built, because the facets of a type depend on the facets of its base.
/// </summary>
/// <remarks>
/// A type that extends a base type holds the content of the base in its own content model, so a violation inside inherited content
/// is reported for the base type and again for every type that extends it, each time at the location of the offending particle.
/// </remarks>
internal static class CompileChecks
{
    /// <summary>Runs the checks.</summary>
    /// <param name="context">The build context that holds what was built.</param>
    /// <param name="derivation">The derivation check.</param>
    /// <param name="particles">The particle restriction step of XSD 1.0, <see langword="null"/> when the pipeline does not compose it.</param>
    /// <param name="definitions">The model group definitions that were built.</param>
    /// <param name="restrictions">The groups and attribute groups that were redefined without a self-reference.</param>
    /// <param name="version">The XSD version.</param>
    /// <param name="reporter">The reporter.</param>
    /// <param name="subsumption">The content model subsumption step of XSD 1.1, <see langword="null"/> when the pipeline does not compose it.</param>
    /// <returns>The substitution groups of the global element declarations.</returns>
    internal static SubstitutionGroups Run(
        BuildContext context,
        TypeDerivationCheck derivation,
        ParticleRestriction? particles,
        IReadOnlyList<ModelGroupDefinition> definitions,
        IReadOnlyList<RedefinitionRestriction> restrictions,
        XsdVersion version,
        XsdIssueReporter reporter,
        ContentSubsumption? subsumption = null
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(derivation);
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(restrictions);
        ArgumentNullException.ThrowIfNull(reporter);

        derivation.ReportAll(context.BuiltComplexTypes, reporter);
        CheckValueConstraints(context, version, reporter);
        CheckTypeTables(context, derivation, reporter);
        var groups = CheckSubstitutionGroups(context, derivation, version, reporter);
        particles?.Substitutions = groups;
        subsumption?.Substitutions = groups;
        CheckContents(context, version, groups, reporter);
        CheckRestrictions(context, particles, subsumption, reporter);
        CheckRedefinitions(context, derivation, particles, subsumption, definitions, restrictions, reporter);
        for (var i = 0; i < definitions.Count; i++)
        {
            AllGroupLimits10.CheckDefinition(definitions[i], version, reporter);
        }

        for (var i = 0; i < context.BuiltAttributeGroups.Count; i++)
        {
            IdAttributeUses.CheckGroup(context.BuiltAttributeGroups[i].Uses, version, reporter);
        }

        return groups;
    }

    // Structures 1.1, 3.12.6 (ta-props-correct): the type of an alternative is xs:error or derived from the declared type.
    private static void CheckTypeTables(BuildContext context, TypeDerivationCheck derivation, XsdIssueReporter reporter)
    {
        for (var i = 0; i < context.FoundElements.Count; i++)
        {
            var element = context.FoundElements[i];
            if (element.TypeTable is { } table && element.TypeDefinition is { } declared)
            {
                table.Check(declared, derivation, reporter);
            }
        }
    }

    private static void CheckValueConstraints(BuildContext context, XsdVersion version, XsdIssueReporter reporter)
    {
        // Datatypes 1.0, 3.2.19: an enumeration value of a type derived from NOTATION names a notation declaration.
        for (var i = 0; i < context.NotationValues.Count; i++)
        {
            var (name, location) = context.NotationValues[i];
            if (!context.Registry.TryGet(XsdSymbolSpace.Notations, name, out _))
            {
                reporter.Report(XsdRuleCodes.SrcResolve, location, $"No notation named '{name}' is declared.");
            }
        }

        for (var i = 0; i < context.FoundElements.Count; i++)
        {
            var element = context.FoundElements[i];
            CheckNotationType(context, element.TypeDefinition, element.Location, version, reporter);
            _ = ValueConstraintCheck.Check(element, context.Assessor, version, reporter, context.Deviations);
        }

        for (var i = 0; i < context.BuiltAttributes.Count; i++)
        {
            var attribute = context.BuiltAttributes[i];
            CheckNotationType(context, attribute.TypeDefinition, attribute.Location, version, reporter);
            _ = ValueConstraintCheck.Check(attribute, context.Assessor, version, reporter, context.Deviations);
        }

        // The use of a local declaration states the constraint of the declaration, which was checked with it.
        for (var i = 0; i < context.BuiltUses.Count; i++)
        {
            if (context.BuiltUses[i].Declaration.IsGlobal)
            {
                _ = ValueConstraintCheck.Check(
                    context.BuiltUses[i],
                    context.Assessor,
                    version,
                    reporter,
                    context.Deviations
                );
            }
        }
    }

    // Datatypes 1.0, 3.2.19: a type derived from NOTATION that a declaration uses carries an enumeration; a restriction step in between needs none.
    // The built-in NOTATION itself is checked too, as are the item and member types of a list and a union.
    private static void CheckNotationType(
        BuildContext context,
        IXsdComponent? type,
        DocumentLocation location,
        XsdVersion version,
        XsdIssueReporter reporter
    )
    {
        if (type is null)
        {
            return;
        }

        // Datatypes, 3.3.19: NOTATION is not used directly, also not as the item type of a list or a member type of a union (XSD 1.1).
        // The types are walked once each, so a union that shares members is not walked exponentially.
        var visited = new HashSet<IXsdComponent>();
        var pending = new Stack<IXsdComponent>();
        pending.Push(type);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (version == XsdVersion.V11 && !visited.Add(current))
            {
                continue;
            }

            if (version == XsdVersion.V11 && current is SimpleTypeDefinition { ItemType: { } item })
            {
                pending.Push(item);
            }
            else if (version == XsdVersion.V11 && current is SimpleTypeDefinition { MemberTypes.Count: > 0 } union)
            {
                foreach (var member in union.MemberTypes)
                {
                    pending.Push(member);
                }
            }
            else if (
                (version == XsdVersion.V11 || current is SimpleTypeDefinition { BaseType: not null })
                && !context.HasEnumeration(current)
                && FacetBase.Resolve(current, version) is { Primitive: PrimitiveKind.Notation }
            )
            {
                reporter.Report(
                    XsdRuleCodes.EnumerationRequiredNotation,
                    location,
                    "NOTATION must not be used directly: a type derived from NOTATION must specify an enumeration."
                );
            }
        }
    }

    // Substitution Group OK (Transitive) of the global declarations that name a head; a head that is not resolved was reported by the resolver.
    private static SubstitutionGroups CheckSubstitutionGroups(
        BuildContext context,
        TypeDerivationCheck derivation,
        XsdVersion version,
        XsdIssueReporter reporter
    )
    {
        var global = new List<ElementDeclaration>();
        for (var i = 0; i < context.FoundElements.Count; i++)
        {
            var element = context.FoundElements[i];
            if (element.IsGlobal && (element.TypeDefinition is not null || element.InheritsType))
            {
                global.Add(element);
            }
        }

        if (version == XsdVersion.V10)
        {
            return SubstitutionGroups.Build(global, derivation, reporter);
        }

        // XSD 1.1: a declaration may be affiliated with several heads.
        return SubstitutionGroups11.Build(global, derivation, reporter).ToSubstitutionGroups();
    }

    private static void CheckContents(
        BuildContext context,
        XsdVersion version,
        SubstitutionGroups groups,
        XsdIssueReporter reporter
    )
    {
        Dictionary<XPathQName, ElementDeclaration>? globals = null;
        if (version == XsdVersion.V11)
        {
            globals = [];
            for (var i = 0; i < context.FoundElements.Count; i++)
            {
                if (context.FoundElements[i].IsGlobal)
                {
                    globals[context.FoundElements[i].Name] = context.FoundElements[i];
                }
            }
        }

        for (var i = 0; i < context.BuiltComplexTypes.Count; i++)
        {
            var type = context.BuiltComplexTypes[i];
            IdAttributeUses.CheckType(type.AttributeUses, version, reporter);
            if (type.NeverOccurringContent is { } never)
            {
                AllGroupLimits10.CheckContent(never, version, reporter);
            }

            if (type.ContentParticle is not { } content)
            {
                continue;
            }

            AllGroupLimits10.CheckContent(content, version, reporter);
            if (version == XsdVersion.V11)
            {
                AllGroupUpa11.Check(content, groups, reporter);
            }

            var group = content.Term switch
            {
                ModelGroup own => own,
                ModelGroupDefinition definition => definition.ModelGroup,
                _ => null,
            };
            if (group is not null)
            {
                ElementDeclarationsConsistent.Check(group, reporter, globals, groups, version == XsdVersion.V11);
            }
        }
    }

    // A group or attribute group that a redefine replaces without a self-reference must restrict the original (src-redefine 6.2, 7.2).
    // The group is compared by Particle Valid (Restriction) in XSD 1.0 and by content model subsumption in XSD 1.1, like the types.
    private static void CheckRedefinitions(
        BuildContext context,
        TypeDerivationCheck derivation,
        ParticleRestriction? particles,
        ContentSubsumption? subsumption,
        IReadOnlyList<ModelGroupDefinition> definitions,
        IReadOnlyList<RedefinitionRestriction> restrictions,
        XsdIssueReporter reporter
    )
    {
        if (restrictions.Count == 0)
        {
            return;
        }

        var groups = new Dictionary<XPathQName, ModelGroupDefinition>();
        for (var i = 0; i < definitions.Count; i++)
        {
            groups[definitions[i].Name] = definitions[i];
        }

        var attributeGroups = new Dictionary<XPathQName, AttributeGroupDefinition>();
        for (var i = 0; i < context.BuiltAttributeGroups.Count; i++)
        {
            attributeGroups[context.BuiltAttributeGroups[i].Name] = context.BuiltAttributeGroups[i];
        }

        for (var i = 0; i < restrictions.Count; i++)
        {
            var restriction = restrictions[i];
            if (restriction.IsGroup)
            {
                if (
                    (particles is not null || subsumption is not null)
                    && groups.TryGetValue(restriction.Redefined, out var group)
                    && groups.TryGetValue(restriction.Original, out var original)
                )
                {
                    var redefinedParticle = Particle.Create(group.Location, 1, 1, group.ModelGroup);
                    var originalParticle = Particle.Create(original.Location, 1, 1, original.ModelGroup);
                    if (particles is not null)
                    {
                        particles.Report(redefinedParticle, originalParticle, reporter);
                    }
                    else
                    {
                        subsumption!.Report(redefinedParticle, originalParticle, reporter);
                    }
                }
            }
            else if (
                attributeGroups.TryGetValue(restriction.Redefined, out var attributeGroup)
                && attributeGroups.TryGetValue(restriction.Original, out var originalGroup)
            )
            {
                derivation.ReportRedefinition(attributeGroup, originalGroup, reporter);
            }
        }
    }

    // Particle Valid (Restriction) of XSD 1.0 is a step that the pipeline composes for 1.0 only; XSD 1.1 checks the restriction by
    // content model subsumption (cos-content-act-restrict). A pipeline without the step checks nothing here (design #146 DP-15).
    private static void CheckRestrictions(
        BuildContext context,
        ParticleRestriction? particles,
        ContentSubsumption? subsumption,
        XsdIssueReporter reporter
    )
    {
        if (particles is null && subsumption is null)
        {
            return;
        }

        for (var i = 0; i < context.BuiltComplexTypes.Count; i++)
        {
            var type = context.BuiltComplexTypes[i];
            if (
                type.DerivationMethod == XsdDerivationMethod.Restriction
                && type.BaseType is ComplexTypeDefinition parent
                && !ReferenceEquals(parent, ComplexTypeDefinition.AnyType)
                && type.ContentParticle is { } restriction
                && parent.ContentParticle is { } original
            )
            {
                if (particles is not null)
                {
                    particles.Report(restriction, original, reporter);
                }
                else
                {
                    subsumption!.Report(restriction, original, reporter);
                }
            }
        }
    }
}
