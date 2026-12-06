#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>The kinds of schema components of Structures section 2.2 and section 3.</summary>
public enum XsdSchemaComponentKind
{
    /// <summary>A simple type definition.</summary>
    SimpleType = 0,

    /// <summary>A complex type definition.</summary>
    ComplexType = 1,

    /// <summary>An attribute declaration.</summary>
    AttributeDeclaration = 2,

    /// <summary>An element declaration.</summary>
    ElementDeclaration = 3,

    /// <summary>An attribute use.</summary>
    AttributeUse = 4,

    /// <summary>An attribute group definition.</summary>
    AttributeGroup = 5,

    /// <summary>A model group definition.</summary>
    ModelGroupDefinition = 6,

    /// <summary>A model group.</summary>
    ModelGroup = 7,

    /// <summary>A particle.</summary>
    Particle = 8,

    /// <summary>A wildcard.</summary>
    Wildcard = 9,

    /// <summary>An identity-constraint definition.</summary>
    IdentityConstraint = 10,

    /// <summary>A notation declaration.</summary>
    Notation = 11,

    /// <summary>An XSD 1.1 assertion.</summary>
    Assertion = 12,

    /// <summary>An XSD 1.1 type alternative.</summary>
    TypeAlternative = 13,

    /// <summary>An XSD 1.1 type table.</summary>
    TypeTable = 14,
}
