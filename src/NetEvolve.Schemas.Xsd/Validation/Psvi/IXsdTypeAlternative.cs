#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>An XSD 1.1 type alternative.</summary>
public interface IXsdTypeAlternative : IXsdSchemaComponent
{
    /// <summary>Gets the XPath test, <see langword="null"/> for the default alternative.</summary>
    string? Test { get; }

    /// <summary>Gets the selected type definition.</summary>
    IXsdTypeDefinition TypeDefinition { get; }
}
