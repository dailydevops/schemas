namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System.Collections.Generic;

/// <summary>The streaming sets of the suite: the cases that run and the cases that are excluded.</summary>
/// <param name="TestSets">The selected sets, in catalog order, each with its included cases only.</param>
/// <param name="Cases">The included cases of all sets.</param>
/// <param name="Exclusions">The excluded cases.</param>
internal sealed record Xslt30Selection(
    IReadOnlyList<Xslt30TestSet> TestSets,
    IReadOnlyList<Xslt30Case> Cases,
    IReadOnlyList<Xslt30Exclusion> Exclusions
);
