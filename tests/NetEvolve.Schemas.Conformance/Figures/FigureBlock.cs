namespace NetEvolve.Schemas.Conformance.Figures;

/// <summary>One generated block of a README.</summary>
/// <param name="Readme">The repository-relative path of the README.</param>
/// <param name="Id">The block id of the markers.</param>
/// <param name="Render">Renders the block content from the counts of the run and the repository root.</param>
public sealed record FigureBlock(string Readme, string Id, Func<FigureResults, string, string> Render);
