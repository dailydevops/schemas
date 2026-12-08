namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

/// <summary>A <c>schema</c> element of an environment: an XSD the engine registers before it compiles the query.</summary>
/// <param name="Uri">The target namespace the catalog gives.</param>
/// <param name="File">The absolute path of the schema document.</param>
internal sealed record Qt3Schema(string Uri, string File);
