#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

using System.Collections.Generic;

/// <summary>An XSD 1.1 type table.</summary>
public interface IXsdTypeTable : IXsdSchemaComponent
{
    /// <summary>Gets the alternatives in document order.</summary>
    IReadOnlyList<IXsdTypeAlternative> Alternatives { get; }

    /// <summary>Gets the default type definition.</summary>
    IXsdTypeAlternative DefaultTypeDefinition { get; }
}
