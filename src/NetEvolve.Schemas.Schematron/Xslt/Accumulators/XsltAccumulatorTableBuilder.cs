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
    private readonly Dictionary<
        XPathQName,
        (XsltAccumulatorComponent Component, int Precedence, bool Exposed)
    > _entries = [];

    private readonly List<(XPathQName Name, XsltAccumulatorComponent Component)> _aliases = [];

    /// <summary>Adds a second name under which an accumulator is read: the name a used package gives it besides its exposed name.</summary>
    /// <param name="name">The alias.</param>
    /// <param name="component">The accumulator.</param>
    internal void AddAlias(XPathQName name, XsltAccumulatorComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);

        _aliases.Add((name, component));
    }

    /// <summary>Adds a declaration.</summary>
    /// <param name="component">The accumulator.</param>
    /// <param name="precedence">The import precedence of its module; a higher number wins.</param>
    /// <param name="problem">The problem when the result is <see langword="false"/>.</param>
    /// <param name="exposed"><see langword="true"/> for an accumulator of a used package that keeps its own name: it meets no other declaration of that name, at any precedence.</param>
    /// <returns><see langword="false"/> when another declaration of the same name and precedence is already added.</returns>
    internal bool TryAdd(
        XsltAccumulatorComponent component,
        int precedence,
        out SchematronProblem problem,
        bool exposed = false
    )
    {
        ArgumentNullException.ThrowIfNull(component);

        problem = default;
        var exists = _entries.TryGetValue(component.Name, out var existing);
        var clash = exists && !ReferenceEquals(existing.Component, component) && (exposed || existing.Exposed);
        if (!clash && (!exists || precedence > existing.Precedence))
        {
            _entries[component.Name] = (component, precedence, exposed);
            return true;
        }

        // A module that is placed twice at one rank adds the same component twice.
        if ((precedence == existing.Precedence || clash) && !ReferenceEquals(existing.Component, component))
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

        foreach (var (name, component) in _aliases)
        {
            // An alias lives under the owner of its package, so it meets no other name: the indexer keeps the table free of a double lookup.
            byName[name] = component;
        }

        return new XsltAccumulatorTable(byName);
    }
}
