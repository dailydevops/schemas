namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>
/// Turns the schema that an <c>xsl:import-schema</c> declaration names into an <see cref="IXPathSchemaProvider"/> (XSLT 3.0, "Importing
/// Schema Components"). The host registers it with <c>SchematronValidatorBuilder.WithSchemaImporter</c>; without a registration
/// <c>xsl:import-schema</c> stays an unsupported construct. The interface lives here so that a schema package can implement it without
/// referencing the Schematron package.
/// </summary>
/// <remarks>
/// The library fetches the schema document through the resolver of the validator, so the deny-by-default policy and the resource limits
/// apply; the implementation only interprets the bytes. It is called once per declaration at build time, must be thread-safe, and may throw
/// an exception that fails the build of the schema.
/// </remarks>
public interface ISchematronSchemaImporter
{
    /// <summary>Creates the provider of the simple types of one imported schema document.</summary>
    /// <param name="request">The namespace, the system identifier, and the content of the schema document.</param>
    /// <returns>The provider; the library combines the providers of several declarations.</returns>
    IXPathSchemaProvider Import(SchematronSchemaImportRequest request);
}
