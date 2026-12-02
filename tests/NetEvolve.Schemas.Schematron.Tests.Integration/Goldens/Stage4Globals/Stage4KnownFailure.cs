namespace NetEvolve.Schemas.Schematron.Tests.Integration.Goldens.Stage4Globals;

using NetEvolve.Schemas.Schematron.Tests.Integration.Conformance.Engine;

/// <summary>A known failure of the stage record.</summary>
/// <param name="Link">The case, its issue, and its reason.</param>
/// <param name="TestSet">The test set the failure is limited to, or <see langword="null"/> when the case fails in every test set that runs it.</param>
internal sealed record Stage4KnownFailure(KnownFailureLink Link, string? TestSet);
