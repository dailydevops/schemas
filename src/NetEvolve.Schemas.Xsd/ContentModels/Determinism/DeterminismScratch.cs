namespace NetEvolve.Schemas.Xsd.ContentModels.Determinism;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.ContentModels.Automaton;
using NetEvolve.Schemas.Xsd.Contracts;

/// <summary>
/// The scratch state of the determinism analysis, kept by a checker so that the content models of one compilation share
/// the sets, queues and tables instead of allocating them again. It is not thread-safe; a compilation checks one model at
/// a time.
/// </summary>
internal sealed class DeterminismScratch
{
    private readonly ParticleOverlap _overlap = new();
    private readonly RegionAnalysis _analysis = new();

    /// <summary>Binds the scratch state to a content model.</summary>
    /// <param name="model">The compiled content model.</param>
    /// <param name="terms">The components of the positions in position order.</param>
    /// <param name="nameOf">Gets the expanded name of a schema name id.</param>
    /// <returns>The analysis, reset for <paramref name="model"/>.</returns>
    internal RegionAnalysis Bind(
        CountingAutomaton model,
        IReadOnlyList<IXsdComponent> terms,
        Func<int, XPathQName> nameOf
    )
    {
        _overlap.Reset(model, terms, nameOf);
        _analysis.Reset(model, _overlap);
        return _analysis;
    }
}
