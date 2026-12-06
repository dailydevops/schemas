#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>A notation declaration.</summary>
public interface IXsdNotation : IXsdSchemaComponent
{
    /// <summary>Gets the system identifier, <see langword="null"/> when absent.</summary>
    string? SystemIdentifier { get; }

    /// <summary>Gets the public identifier, <see langword="null"/> when absent.</summary>
    string? PublicIdentifier { get; }
}
