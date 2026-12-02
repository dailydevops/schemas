namespace NetEvolve.Schemas.Xsd.Derivation.Types;

using System.Collections.Generic;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.ContentModels.Automaton;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Elements;

/// <summary>
/// Bounds the walkers of the derivation checks: a group definition that is referenced many times expands exponentially when a
/// walker visits every reference, so a particle whose expansion passes the position ceiling is refused up front.
/// </summary>
internal static class ParticleExpansion
{
    /// <summary>Throws when the particle expands to more nodes than the position ceiling allows.</summary>
    /// <param name="particle">The particle.</param>
    /// <exception cref="SchemaCompilationException">The expansion passes <see cref="CountingAutomatonCompiler.MaxPositions"/>.</exception>
    internal static void EnsureWithinCeiling(Particle particle)
    {
        ArgumentNullException.ThrowIfNull(particle);

        if (Count(particle, new Dictionary<ModelGroup, long>()) <= CountingAutomatonCompiler.MaxPositions)
        {
            return;
        }

        var rule = XsdRuleCodes.EngineRules[0];
        throw new SchemaCompilationException(
            [
                new ValidationIssue(
                    rule.Code,
                    rule.DefaultSeverity,
                    $"The content model has more than {CountingAutomatonCompiler.MaxPositions} nodes after the group references are expanded.",
                    particle.Location,
                    rule.Id
                ),
            ]
        );
    }

    // Counts every node once per reference and stops adding at the ceiling; a group on the path (a circular definition, which the
    // resolver reports) counts as one node.
    private static long Count(Particle particle, Dictionary<ModelGroup, long> sizes)
    {
        var group = particle.Term switch
        {
            ModelGroup own => own,
            ModelGroupDefinition definition => definition.ModelGroup,
            _ => null,
        };
        if (group is null)
        {
            return 1;
        }

        if (sizes.TryGetValue(group, out var known))
        {
            return known;
        }

        sizes[group] = 1;
        long total = 1;
        for (var i = 0; i < group.Particles.Count && total <= CountingAutomatonCompiler.MaxPositions; i++)
        {
            total += Count(group.Particles[i], sizes);
        }

        total = System.Math.Min(total, CountingAutomatonCompiler.MaxPositions + 1L);
        sizes[group] = total;
        return total;
    }
}
