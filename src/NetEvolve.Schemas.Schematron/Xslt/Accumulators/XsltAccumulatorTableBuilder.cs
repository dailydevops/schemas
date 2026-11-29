namespace NetEvolve.Schemas.Schematron.Xslt.Accumulators;

using System.Collections.Generic;
using NetEvolve.Arguments;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// Collects the accumulators of one schema: two declarations of one expanded name at the same import precedence are the static error
/// XTSE3350, the one of the higher precedence wins, and one of a lower precedence is ignored.
/// </summary>
internal sealed class XsltAccumulatorTableBuilder
{
    private readonly Dictionary<XPathQName, (XsltAccumulatorComponent Component, int Precedence)> _entries = [];

    /// <summary>Adds a declaration.</summary>
    /// <param name="component">The accumulator.</param>
    /// <param name="precedence">The import precedence of its module; a higher number wins.</param>
    /// <param name="problem">The problem when the result is <see langword="false"/>.</param>
    /// <returns><see langword="false"/> when another declaration of the same name and precedence is already added.</returns>
    internal bool TryAdd(XsltAccumulatorComponent component, int precedence, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(component);

        problem = default;
        if (!_entries.TryGetValue(component.Name, out var existing) || precedence > existing.Precedence)
        {
            _entries[component.Name] = (component, precedence);
            return true;
        }

        // A module that is placed twice at one rank adds the same component twice.
        if (precedence == existing.Precedence && !ReferenceEquals(existing.Component, component))
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.LetDuplicate,
                $"The accumulator '{component.DisplayName}' is declared more than once at the same import precedence; the other declaration is at line {existing.Component.Location.Line}.",
                component.Location,
                "XTSE3350"
            );
            return false;
        }

        return true;
    }

    /// <summary>Creates the table.</summary>
    /// <returns>The table.</returns>
    internal XsltAccumulatorTable Build()
    {
        var byName = new Dictionary<XPathQName, XsltAccumulatorComponent>(_entries.Count);
        foreach (var pair in _entries)
        {
            byName.Add(pair.Key, pair.Value.Component);
        }

        return new XsltAccumulatorTable(byName);
    }
}
