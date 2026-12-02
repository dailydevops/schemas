namespace NetEvolve.Schemas.Schematron.Loading.Inclusion;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;

/// <summary>The duplicate id check of a schema that merged a top-level <c>extends</c> (#389).</summary>
internal sealed partial class ResolveRun
{
    // The ids of patterns, rules, diagnostics, properties, and phases are unique in the merged schema; the later element is
    // reported. Only a schema with a top-level extends is checked, so the result for every other schema stays as it was.
    private void CheckDuplicateIds(SchematronSchema schema)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pattern in schema.Patterns)
        {
            Check(seen, pattern.Id, pattern);
            foreach (var rule in pattern.Rules)
            {
                Check(seen, rule.Id, rule);
            }
        }

        foreach (var rules in schema.Rules)
        {
            foreach (var rule in rules.Rules)
            {
                Check(seen, rule.Id, rule);
            }
        }

        if (schema.Diagnostics is { } diagnostics)
        {
            foreach (var diagnostic in diagnostics.Items)
            {
                Check(seen, diagnostic.Id, diagnostic);
            }
        }

        if (schema.Properties is { } properties)
        {
            foreach (var property in properties.Items)
            {
                Check(seen, property.Id, property);
            }
        }

        foreach (var phase in schema.Phases)
        {
            Check(seen, phase.Id, phase);
        }
    }

    private void Check(HashSet<string> seen, string? id, SchematronNode node)
    {
        if (id is not null && !seen.Add(id))
        {
            Report(SchematronDiagnosticCodes.IdDuplicate, $"The id '{id}' is declared more than once.", node.Location);
        }
    }
}
