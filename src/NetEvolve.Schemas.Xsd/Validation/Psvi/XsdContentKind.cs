#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>The content type variety of a complex type definition.</summary>
public enum XsdContentKind
{
    /// <summary>Empty content.</summary>
    Empty = 0,

    /// <summary>Simple content.</summary>
    Simple = 1,

    /// <summary>Element-only content.</summary>
    ElementOnly = 2,

    /// <summary>Mixed content.</summary>
    Mixed = 3,
}
