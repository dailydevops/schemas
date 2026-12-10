namespace NetEvolve.Schemas.Xsd.ContentModels.Determinism;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.ContentModels.Automaton;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;

/// <summary>The region analysis behind <see cref="IDeterminismCheck"/>.</summary>
internal sealed class DeterminismChecker : IDeterminismCheck
{
    // A checker belongs to one compilation run, which is single threaded, so its buffers are reused for every model.
    private readonly RegionAnalysis _scratch = new();
    private readonly bool _ownNamesOnly;

    /// <summary>Initializes a new instance of the <see cref="DeterminismChecker"/> class.</summary>
    /// <param name="ownNamesOnly">Whether an element particle competes by its declared name only, not by its substitution group members.</param>
    internal DeterminismChecker(bool ownNamesOnly = false) => _ownNamesOnly = ownNamesOnly;

    /// <inheritdoc />
    public bool Check(
        CountingAutomaton model,
        IReadOnlyList<IXsdComponent> terms,
        Func<int, XPathQName> nameOf,
        XsdIssueReporter reporter,
        DocumentLocation location
    ) => DeterminismCheck.Check(model, terms, nameOf, reporter, location, _scratch, _ownNamesOnly);
}
