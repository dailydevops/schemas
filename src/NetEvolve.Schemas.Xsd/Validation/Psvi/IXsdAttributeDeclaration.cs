#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>An attribute declaration.</summary>
public interface IXsdAttributeDeclaration : IXsdSchemaComponent
{
    /// <summary>Gets a value indicating whether the declaration is global.</summary>
    bool IsGlobal { get; }

    /// <summary>Gets the simple type definition.</summary>
    IXsdSimpleTypeDefinition TypeDefinition { get; }

    /// <summary>Gets the value constraint.</summary>
    XsdValueConstraint ValueConstraint { get; }

    /// <summary>Gets a value indicating whether the attribute is inheritable (XSD 1.1).</summary>
    bool IsInheritable { get; }
}
