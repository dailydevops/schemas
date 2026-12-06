#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>An attribute use.</summary>
public interface IXsdAttributeUse : IXsdSchemaComponent
{
    /// <summary>Gets a value indicating whether the attribute is required.</summary>
    bool IsRequired { get; }

    /// <summary>Gets the attribute declaration.</summary>
    IXsdAttributeDeclaration AttributeDeclaration { get; }

    /// <summary>Gets the value constraint of the use, which overrides the one of the declaration.</summary>
    XsdValueConstraint ValueConstraint { get; }

    /// <summary>Gets a value indicating whether the attribute is inheritable (XSD 1.1).</summary>
    bool IsInheritable { get; }
}
