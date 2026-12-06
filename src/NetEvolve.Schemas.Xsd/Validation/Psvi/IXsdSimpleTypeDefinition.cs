#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

using System.Collections.Generic;

/// <summary>A simple type definition.</summary>
public interface IXsdSimpleTypeDefinition : IXsdTypeDefinition
{
    /// <summary>Gets the variety.</summary>
    XsdSimpleTypeVariety Variety { get; }

    /// <summary>Gets the item type of a list type, otherwise <see langword="null"/>.</summary>
    IXsdSimpleTypeDefinition? ItemType { get; }

    /// <summary>Gets the member types of a union type, otherwise empty.</summary>
    IReadOnlyList<IXsdSimpleTypeDefinition> MemberTypes { get; }

    /// <summary>Gets the constraining facets.</summary>
    IReadOnlyList<IXsdFacetConstraint> Facets { get; }
}
