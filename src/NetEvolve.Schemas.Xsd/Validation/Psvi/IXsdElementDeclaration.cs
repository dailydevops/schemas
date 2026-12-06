#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

using System.Collections.Generic;

/// <summary>An element declaration.</summary>
public interface IXsdElementDeclaration : IXsdSchemaComponent
{
    /// <summary>Gets a value indicating whether the declaration is global.</summary>
    bool IsGlobal { get; }

    /// <summary>Gets the type definition.</summary>
    IXsdTypeDefinition TypeDefinition { get; }

    /// <summary>Gets a value indicating whether the element may be nilled.</summary>
    bool IsNillable { get; }

    /// <summary>Gets the value constraint.</summary>
    XsdValueConstraint ValueConstraint { get; }

    /// <summary>Gets a value indicating whether the element is abstract.</summary>
    bool IsAbstract { get; }

    /// <summary>Gets the blocked substitution and derivation methods.</summary>
    XsdDerivationKinds Block { get; }

    /// <summary>Gets the forbidden derivation methods of the substitution group.</summary>
    XsdDerivationKinds Final { get; }

    /// <summary>Gets the substitution group affiliations.</summary>
    IReadOnlyList<IXsdElementDeclaration> SubstitutionGroupAffiliations { get; }

    /// <summary>Gets the identity-constraint definitions.</summary>
    IReadOnlyList<IXsdIdentityConstraint> IdentityConstraints { get; }

    /// <summary>Gets the XSD 1.1 type table, <see langword="null"/> when there is none.</summary>
    IXsdTypeTable? TypeTable { get; }
}
