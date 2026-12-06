#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>A type definition: a simple or a complex type.</summary>
public interface IXsdTypeDefinition : IXsdSchemaComponent
{
    /// <summary>Gets a value indicating whether the type has no name.</summary>
    bool IsAnonymous { get; }

    /// <summary>Gets the base type, <see langword="null"/> for <c>xs:anyType</c>.</summary>
    IXsdTypeDefinition? BaseType { get; }

    /// <summary>Gets the methods of derivation that the final property forbids.</summary>
    XsdDerivationKinds Final { get; }
}
