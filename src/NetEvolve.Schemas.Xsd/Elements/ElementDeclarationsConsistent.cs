namespace NetEvolve.Schemas.Xsd.Elements;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Substitution;
using NetEvolve.Schemas.Xsd.TypeAlternatives;

/// <summary>
/// Element Declarations Consistent (Structures 1.0, section 3.8.6, <c>cos-element-consistent</c>): all element particles of one
/// content model that have the same expanded name must have the same type definition.
/// </summary>
/// <remarks>
/// The walk enters nested model groups and model group definitions, but not the content of an element. Two anonymous types
/// are always different types. A particle whose type is not resolved is skipped, so an unresolved reference causes no second
/// error. In XSD 1.1 the type tables of the particles must be equivalent too, and equivalent to the type table of a top-level
/// declaration of the same name that a strict or lax wildcard particle of the content model matches. Limitations: the
/// substitution group members of a particle (XSD-12 #239) and the open content wildcard of the complex type are not compared.
/// </remarks>
internal static class ElementDeclarationsConsistent
{
    /// <summary>Checks a content model and reports each element that disagrees with an earlier one of the same name.</summary>
    /// <param name="modelGroup">The model group of the content model, after the references are resolved.</param>
    /// <param name="reporter">The reporter.</param>
    /// <param name="globals">The top-level element declarations by name for the wildcard clause (XSD 1.1), <see langword="null"/> for none.</param>
    /// <param name="groups">The substitution groups: a particle of a head also stands for the members of its group; <see langword="null"/> for none.</param>
    /// <param name="abstractMembers">Whether the abstract members of a group count too (XSD 1.1).</param>
    internal static void Check(
        ModelGroup modelGroup,
        XsdIssueReporter reporter,
        IReadOnlyDictionary<XPathQName, ElementDeclaration>? globals = null,
        SubstitutionGroups? groups = null,
        bool abstractMembers = false
    )
    {
        ArgumentNullException.ThrowIfNull(modelGroup);
        ArgumentNullException.ThrowIfNull(reporter);

        HashSet<ModelGroup>? visited = null;
        var types = new Dictionary<XPathQName, (object Type, TypeTable? Table, DocumentLocation Location)>(
            modelGroup.Particles.Count
        );
        var wildcards = globals is { Count: > 0 } ? new List<IWildcard>() : null;
        var walk = new SubstitutionContext(groups, abstractMembers);
        Walk(modelGroup, modelGroup, types, wildcards, ref visited, reporter, 1, walk);
        if (wildcards is { Count: > 0 })
        {
            CheckWildcards(types, wildcards, globals!, reporter);
        }
    }

    // XSD 1.1: the type table of an element that a strict or lax wildcard of the same model also matches must equal that of the global declaration.
    private static void CheckWildcards(
        Dictionary<XPathQName, (object Type, TypeTable? Table, DocumentLocation Location)> types,
        List<IWildcard> wildcards,
        IReadOnlyDictionary<XPathQName, ElementDeclaration> globals,
        XsdIssueReporter reporter
    )
    {
        foreach (var entry in types)
        {
            if (
                globals.TryGetValue(entry.Key, out var global)
                && !TypeTable.AreEquivalent(entry.Value.Table, global.TypeTable)
                && wildcards.Exists(w => w.Allows(entry.Key))
            )
            {
                reporter.Report(
                    XsdRuleLookup.CosElementConsistent,
                    entry.Value.Location,
                    $"The type table of the element '{entry.Key}' differs from that of the top-level element that a wildcard of the content model matches.",
                    "cos-element-consistent"
                );
            }
        }
    }

    private static void Walk(
        ModelGroup root,
        ModelGroup group,
        Dictionary<XPathQName, (object Type, TypeTable? Table, DocumentLocation Location)> types,
        List<IWildcard>? wildcards,
        ref HashSet<ModelGroup>? visited,
        XsdIssueReporter reporter,
        int depth,
        SubstitutionContext substitution
    )
    {
        if (depth > NestingLimit.MaxDepth)
        {
            NestingLimit.Report(reporter, group.Location);
            return;
        }

        for (var i = 0; i < group.Particles.Count; i++)
        {
            var particle = group.Particles[i];
            switch (particle.Term)
            {
                case ElementDeclaration element:
                    Compare(element, particle, types, reporter);
                    CompareMembers(element, particle, types, reporter, substitution);
                    break;
                case IWildcard wildcard
                    when wildcards is not null && wildcard.ProcessContents != XsdProcessContents.Skip:
                    wildcards.Add(wildcard);
                    break;
                case ModelGroup nested:
                    Walk(root, nested, types, wildcards, ref visited, reporter, depth + 1, substitution);
                    break;
                case ModelGroupDefinition definition when (visited ??= [root]).Add(definition.ModelGroup):
                    // Each definition is walked once, which also ends a circular definition; the set exists only once a reference occurs.
                    Walk(root, definition.ModelGroup, types, wildcards, ref visited, reporter, depth + 1, substitution);
                    break;
            }
        }
    }

    private readonly struct SubstitutionContext
    {
        internal SubstitutionContext(SubstitutionGroups? groups, bool abstractMembers)
        {
            Groups = groups;
            AbstractMembers = abstractMembers;
        }

        internal SubstitutionGroups? Groups { get; }

        internal bool AbstractMembers { get; }
    }

    // The members of the substitution group of a head can stand where the head does, so they have to agree on the type as well.
    private static void CompareMembers(
        ElementDeclaration element,
        Particle particle,
        Dictionary<XPathQName, (object Type, TypeTable? Table, DocumentLocation Location)> types,
        XsdIssueReporter reporter,
        SubstitutionContext substitution
    )
    {
        if (substitution.Groups is not { } groups || !element.IsGlobal || !groups.TryGetGroup(element, out var members))
        {
            return;
        }

        for (var i = 0; i < members.Count; i++)
        {
            if (
                members[i] is ElementDeclaration member
                && !ReferenceEquals(member, element)
                && (substitution.AbstractMembers || !member.IsAbstract)
            )
            {
                Compare(member, particle, types, reporter);
            }
        }
    }

    private static void Compare(
        ElementDeclaration element,
        Particle particle,
        Dictionary<XPathQName, (object Type, TypeTable? Table, DocumentLocation Location)> types,
        XsdIssueReporter reporter
    )
    {
        var type = element.TypeIdentity;
        if (type is null)
        {
            return;
        }

        if (!types.TryGetValue(element.Name, out var first))
        {
            types.Add(element.Name, (type, element.TypeTable, particle.Location));
        }
        else if (!ReferenceEquals(first.Type, type) || !TypeTable.AreEquivalent(first.Table, element.TypeTable))
        {
            reporter.Report(
                XsdRuleLookup.CosElementConsistent,
                particle.Location,
                $"The elements named '{element.Name}' in one content model have different types or type tables.",
                "cos-element-consistent"
            );
        }
    }
}
