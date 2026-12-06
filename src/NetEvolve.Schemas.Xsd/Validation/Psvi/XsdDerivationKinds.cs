#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

using System;

/// <summary>The derivation methods that a final, block, or derivation property names.</summary>
[Flags]
public enum XsdDerivationKinds
{
    /// <summary>No method.</summary>
    None = 0,

    /// <summary>Derivation by extension.</summary>
    Extension = 1,

    /// <summary>Derivation by restriction.</summary>
    Restriction = 2,

    /// <summary>Derivation of a list type.</summary>
    List = 4,

    /// <summary>Derivation of a union type.</summary>
    Union = 8,

    /// <summary>Substitution.</summary>
    Substitution = 16,
}
