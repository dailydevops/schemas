#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>A constraining facet of a simple type definition.</summary>
public interface IXsdFacetConstraint
{
    /// <summary>Gets the local name of the facet, for example <c>maxLength</c>.</summary>
    string Name { get; }

    /// <summary>Gets the lexical value of the facet.</summary>
    string Value { get; }

    /// <summary>Gets a value indicating whether the facet is fixed.</summary>
    bool IsFixed { get; }
}
