namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

/// <summary>A dependency of a test set or a case, as the catalog states it.</summary>
/// <param name="Kind">The element name: <c>spec</c> or <c>feature</c> for the ones that decide the selection.</param>
/// <param name="Value">The value attribute.</param>
/// <param name="Satisfied">The <c>satisfied</c> attribute; <see langword="false"/> means the case needs the dependency to be unmet.</param>
internal sealed record Xslt30Dependency(string Kind, string? Value, bool Satisfied);
