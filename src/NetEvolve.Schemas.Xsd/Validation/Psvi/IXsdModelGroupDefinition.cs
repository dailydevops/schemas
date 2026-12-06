#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>A model group definition.</summary>
public interface IXsdModelGroupDefinition : IXsdSchemaComponent
{
    /// <summary>Gets the model group.</summary>
    IXsdModelGroup ModelGroup { get; }
}
