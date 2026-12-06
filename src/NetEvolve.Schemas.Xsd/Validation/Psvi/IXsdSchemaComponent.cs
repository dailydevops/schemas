#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

using NetEvolve.Schemas.XPath.Api;

/// <summary>A compiled schema component (Structures section 2.2). Read-only; immutable once the schema is built.</summary>
public interface IXsdSchemaComponent
{
    /// <summary>Gets the kind of the component.</summary>
    XsdSchemaComponentKind Kind { get; }

    /// <summary>Gets the expanded name, <see langword="default"/> for an anonymous component.</summary>
    XPathQName Name { get; }

    /// <summary>Gets the location of the declaring syntax; its source is the schema document (PSVI schema information).</summary>
    DocumentLocation Location { get; }
}
