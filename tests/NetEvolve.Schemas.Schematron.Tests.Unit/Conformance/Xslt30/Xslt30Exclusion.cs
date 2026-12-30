namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

/// <summary>A case that cannot apply to this library, with the reason that goes into the pull request.</summary>
/// <param name="CaseId">The case id.</param>
/// <param name="Reason">The reason.</param>
internal sealed record Xslt30Exclusion(string CaseId, string Reason);
