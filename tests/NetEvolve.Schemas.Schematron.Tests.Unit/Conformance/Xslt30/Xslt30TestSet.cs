namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System.Collections.Generic;

/// <summary>A test set of the catalog with its cases.</summary>
/// <param name="Name">The name of the set.</param>
/// <param name="Dependencies">The dependencies of the set.</param>
/// <param name="Cases">The cases in file order.</param>
internal sealed record Xslt30TestSet(
    string Name,
    IReadOnlyList<Xslt30Dependency> Dependencies,
    IReadOnlyList<Xslt30Case> Cases
);
