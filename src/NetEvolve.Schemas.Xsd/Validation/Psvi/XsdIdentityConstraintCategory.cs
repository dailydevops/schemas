#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>The category of an identity-constraint definition.</summary>
public enum XsdIdentityConstraintCategory
{
    /// <summary>A unique constraint.</summary>
    Unique = 0,

    /// <summary>A key constraint.</summary>
    Key = 1,

    /// <summary>A key reference.</summary>
    KeyRef = 2,
}
