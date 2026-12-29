namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

/// <summary>A source document of an environment.</summary>
/// <param name="Role">The role: <c>.</c> for the global context item, or a variable name with a leading <c>$</c>.</param>
/// <param name="File">The absolute path of the file, or <see langword="null"/>.</param>
/// <param name="IsStreaming">Whether the catalog asks for the document to be streamed.</param>
internal sealed record Xslt30Source(string? Role, string? File, bool IsStreaming);
