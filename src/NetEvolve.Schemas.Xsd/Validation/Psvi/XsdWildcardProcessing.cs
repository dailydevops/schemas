#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>How a wildcard assesses the information items that it matches.</summary>
public enum XsdWildcardProcessing
{
    /// <summary>Strict assessment.</summary>
    Strict = 0,

    /// <summary>Lax assessment.</summary>
    Lax = 1,

    /// <summary>No assessment.</summary>
    Skip = 2,
}
