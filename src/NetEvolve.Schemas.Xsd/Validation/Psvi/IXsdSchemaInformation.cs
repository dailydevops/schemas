#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation infoset (#90)

namespace NetEvolve.Schemas.Xsd;

using System.Collections.Generic;

/// <summary>
/// The schema information of one target namespace (XSD part 1, PSVI schema information): the namespace and the schema documents that
/// contributed components to it. Read-only; immutable once the schema is built.
/// </summary>
/// <remarks>
/// Limitations: the schema documents are named by the system identifier of the document that declared a component, so a document that
/// contributed no component of the namespace (for example one that holds only annotations) is not listed; the list does not tell which
/// components came from which document.
/// </remarks>
public interface IXsdSchemaInformation
{
    /// <summary>Gets the target namespace, empty for components that are in no namespace.</summary>
    string TargetNamespace { get; }

    /// <summary>Gets the system identifiers of the schema documents that declared components of the namespace, in ordinal order; an entry is empty when a document has no system identifier.</summary>
    IReadOnlyList<string> SchemaDocuments { get; }
}
