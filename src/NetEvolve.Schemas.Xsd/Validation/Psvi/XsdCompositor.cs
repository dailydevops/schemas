#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>The compositor of a model group.</summary>
public enum XsdCompositor
{
    /// <summary>A sequence.</summary>
    Sequence = 0,

    /// <summary>A choice.</summary>
    Choice = 1,

    /// <summary>An all group.</summary>
    All = 2,
}
