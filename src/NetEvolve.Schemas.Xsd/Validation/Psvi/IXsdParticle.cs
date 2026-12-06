#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>A particle.</summary>
public interface IXsdParticle : IXsdSchemaComponent
{
    /// <summary>Gets the minimum number of occurrences.</summary>
    int MinOccurs { get; }

    /// <summary>Gets the maximum number of occurrences, <see langword="null"/> for unbounded.</summary>
    int? MaxOccurs { get; }

    /// <summary>Gets the term: an element declaration, a wildcard, or a model group.</summary>
    IXsdSchemaComponent Term { get; }
}
