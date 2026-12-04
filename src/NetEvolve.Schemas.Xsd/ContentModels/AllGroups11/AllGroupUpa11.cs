namespace NetEvolve.Schemas.Xsd.ContentModels.AllGroups11;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.Substitution;
using NetEvolve.Schemas.Xsd.Wildcards.Negation;

/// <summary>
/// Unique Particle Attribution of an <c>all</c> group of XSD 1.1 (Structures 3.8.6, <c>cos-nonambig</c>): an all group is no
/// automaton, so its members are compared in pairs. Two element members compete when an element can be the one of both, which
/// happens when one is in the substitution group of the other or both are in a common group; two wildcard members compete when
/// they allow a common namespace; an element and a wildcard do not compete, because the declaration wins.
/// </summary>
/// <remarks>
/// Two element members of one name are reported with the members of the group (<see cref="Versioning.Rules10.AllGroupLimits10"/>).
/// The members of nested all groups are members of the group that holds them. Limitation: the pairs are compared in
/// quadratic time, and the all group of a type is limited by the nesting ceiling and the expansion ceiling of the validation model.
/// </remarks>
internal static class AllGroupUpa11
{
    /// <summary>Checks the content particle of a complex type when its term is an all group.</summary>
    /// <param name="content">The content particle.</param>
    /// <param name="groups">The substitution groups of the global element declarations.</param>
    /// <param name="reporter">Receives the errors.</param>
    internal static void Check(Particle content, SubstitutionGroups groups, XsdIssueReporter reporter)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(reporter);

        var group = content.Term switch
        {
            ModelGroup own => own,
            ModelGroupDefinition definition => definition.ModelGroup,
            _ => null,
        };
        if (group is not { Compositor: ModelGroupCompositor.All })
        {
            return;
        }

        var leaves = new List<Particle>();
        Collect(group, leaves, [group], 0);
        for (var i = 1; i < leaves.Count; i++)
        {
            for (var j = 0; j < i; j++)
            {
                if (Competes(leaves[j], leaves[i], groups))
                {
                    reporter.Report(
                        XsdRuleCodes.CosNonambig,
                        leaves[i].Location,
                        "The content model is ambiguous: the all group members at "
                            + leaves[j].Location
                            + " and at "
                            + leaves[i].Location
                            + " can match the same element."
                    );
                }
            }
        }
    }

    private static void Collect(ModelGroup group, List<Particle> leaves, HashSet<ModelGroup> visited, int depth)
    {
        if (depth > NestingLimit.MaxDepth)
        {
            return;
        }

        foreach (var member in group.Particles)
        {
            switch (member.Term)
            {
                case ModelGroupDefinition { ModelGroup.Compositor: ModelGroupCompositor.All } definition
                    when visited.Add(definition.ModelGroup):
                    // Each definition is collected once, which also ends a circular reference.
                    Collect(definition.ModelGroup, leaves, visited, depth + 1);
                    break;
                case ElementDeclaration or IWildcard when member.MaxOccurs != 0:
                    leaves.Add(member);
                    break;
            }
        }
    }

    private static bool Competes(Particle first, Particle second, SubstitutionGroups groups) =>
        (first.Term, second.Term) switch
        {
            (IWildcard left, IWildcard right) => NegatedWildcard
                .ConstraintOf(left)
                .Overlaps(NegatedWildcard.ConstraintOf(right)),
            (ElementDeclaration left, ElementDeclaration right) => left.Name != right.Name
                && SharesAnElement(left, right, groups),
            _ => false,
        };

    // The elements that can stand for the member are the head and the members of its group (the abstract ones too, in XSD 1.1).
    private static bool SharesAnElement(ElementDeclaration left, ElementDeclaration right, SubstitutionGroups groups)
    {
        var rightMembers = groups.GetMembers(right);
        foreach (var candidate in groups.GetMembers(left))
        {
            foreach (var other in rightMembers)
            {
                if (candidate.Name == other.Name)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
