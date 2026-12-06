namespace NetEvolve.Schemas.Xsd.Substitution;

using System.Collections.Generic;
using NetEvolve.Schemas.Xsd.Diagnostics;

/// <summary>
/// The ceiling for the work of the substitution groups: every group member, every step of an affiliation chain, and every
/// reachable head counts once. The member lists of a chain grow quadratically with its length, so a small schema can ask for
/// any amount; past the ceiling the computation stops with an engine error and never exhausts the memory.
/// </summary>
internal sealed class SubstitutionBudget
{
    /// <summary>The most members, chain steps, and reached heads that one computation counts.</summary>
    internal const long MaxMembers = 1_000_000;

    private long _used;

    /// <summary>Counts one unit of work.</summary>
    /// <param name="location">The location of the declaration that is processed.</param>
    /// <exception cref="SchemaCompilationException">The ceiling <see cref="MaxMembers"/> is passed.</exception>
    internal void Charge(DocumentLocation location)
    {
        if (++_used <= MaxMembers)
        {
            return;
        }

        var rule = XsdRuleLookup.Find(XsdRuleCodes.SubstitutionGroupCeilingExceeded);
        throw new SchemaCompilationException([
            new ValidationIssue(
                rule.Code,
                rule.DefaultSeverity,
                $"The substitution groups have more than {MaxMembers} members.",
                location,
                rule.Id
            ),
        ]);
    }
}
