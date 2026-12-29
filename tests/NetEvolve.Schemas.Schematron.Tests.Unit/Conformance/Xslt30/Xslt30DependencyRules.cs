namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System.Collections.Generic;

/// <summary>
/// Which dependencies of the catalog this library cannot meet. A case is excluded only when one of its dependencies is unmet
/// and cannot be met: the library reports <c>system-property('xsl:is-schema-aware')</c> as <c>no</c>, and it runs XSLT 3.0 and later,
/// so a case that is limited to XSLT 1.0 or 2.0 does not apply.
/// </summary>
internal static class Xslt30DependencyRules
{
    /// <summary>Finds the first unmet dependency.</summary>
    /// <param name="dependencies">The dependencies of the set, then of the case.</param>
    /// <returns>The reason, or <see langword="null"/> when the case applies.</returns>
    public static string? UnmetReason(IEnumerable<Xslt30Dependency> dependencies)
    {
        foreach (var dependency in dependencies)
        {
            var met = IsMet(dependency);
            if (met is false)
            {
                return dependency.Kind == "spec"
                    ? $"The case is limited to the specification '{dependency.Value}', and this library runs XSLT 3.0."
                    : $"The case needs the feature '{dependency.Value}', which this library does not offer (system-property is-schema-aware is no).";
            }
        }

        return null;
    }

    // true: met, false: unmet and cannot be met, null: not decided here.
    private static bool? IsMet(Xslt30Dependency dependency)
    {
        bool? holds = dependency switch
        {
            { Kind: "feature", Value: "schema_aware" } => false,
            { Kind: "spec", Value: "XSLT10" or "XSLT20" } => false,
            { Kind: "spec", Value: "XSLT10+" or "XSLT20+" or "XSLT30" or "XSLT30+" } => true,
            _ => null,
        };
        return holds is { } value ? value == dependency.Satisfied : null;
    }
}
