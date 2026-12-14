namespace NetEvolve.Schemas.Schematron.Xslt.ImportSchema;

/// <summary>
/// The registration file of the import-schema folder. The shared catalog deliberately does not know <c>xsl:import-schema</c>: the
/// instruction exists only for a build whose host registered a schema importer, so <see cref="XsltImportSchemaRegistry"/> adds it per
/// build, and without an importer the element stays the unsupported construct error (#23).
/// </summary>
internal static class Registration { }
