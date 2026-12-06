#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

using System.Collections.Generic;

/// <summary>An identity-constraint definition.</summary>
public interface IXsdIdentityConstraint : IXsdSchemaComponent
{
    /// <summary>Gets the category.</summary>
    XsdIdentityConstraintCategory Category { get; }

    /// <summary>Gets the selector expression.</summary>
    string Selector { get; }

    /// <summary>Gets the field expressions.</summary>
    IReadOnlyList<string> Fields { get; }

    /// <summary>Gets the referenced key or unique constraint of a key reference, otherwise <see langword="null"/>.</summary>
    IXsdIdentityConstraint? ReferencedKey { get; }
}
