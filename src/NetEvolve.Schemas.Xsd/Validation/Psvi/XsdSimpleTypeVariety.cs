#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>The variety of a simple type definition.</summary>
public enum XsdSimpleTypeVariety
{
    /// <summary>An atomic type.</summary>
    Atomic = 0,

    /// <summary>A list type.</summary>
    List = 1,

    /// <summary>A union type.</summary>
    Union = 2,
}
