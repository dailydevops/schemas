namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

/// <summary>The decision on one case.</summary>
/// <param name="Passed">Whether every assertion held.</param>
/// <param name="Reason">Why it did not, or <see langword="null"/>.</param>
internal sealed record Xslt30Verdict(bool Passed, string? Reason);
