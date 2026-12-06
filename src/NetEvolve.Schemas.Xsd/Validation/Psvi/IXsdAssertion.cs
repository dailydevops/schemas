#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>An XSD 1.1 assertion.</summary>
public interface IXsdAssertion : IXsdSchemaComponent
{
    /// <summary>Gets the XPath expression of the assertion.</summary>
    string Test { get; }
}
