#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>The kind of a value constraint.</summary>
public enum XsdValueConstraintKind
{
    /// <summary>No value constraint.</summary>
    None = 0,

    /// <summary>A default value.</summary>
    Default = 1,

    /// <summary>A fixed value.</summary>
    Fixed = 2,
}
