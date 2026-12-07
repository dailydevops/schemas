namespace NetEvolve.Schemas.Xsd.Validation.Annotations;

using System.Collections.Generic;

/// <summary>The schema information of one target namespace (<see cref="IXsdSchemaInformation"/>).</summary>
internal sealed class SchemaInformation(string targetNamespace, IReadOnlyList<string> schemaDocuments)
    : IXsdSchemaInformation
{
    /// <inheritdoc />
    public string TargetNamespace { get; } = targetNamespace;

    /// <inheritdoc />
    public IReadOnlyList<string> SchemaDocuments { get; } = schemaDocuments;
}
