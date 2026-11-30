namespace NetEvolve.Schemas.Conformance.Figures;

/// <summary>A block whose committed content differs from the generated content.</summary>
/// <param name="Readme">The repository-relative path of the README.</param>
/// <param name="Id">The block id.</param>
/// <param name="Committed">The committed content.</param>
/// <param name="Generated">The generated content.</param>
public sealed record StaleBlock(string Readme, string Id, string Committed, string Generated);
