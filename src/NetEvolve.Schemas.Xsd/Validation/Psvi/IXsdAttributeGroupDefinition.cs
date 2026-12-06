#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

using System.Collections.Generic;

/// <summary>An attribute group definition.</summary>
public interface IXsdAttributeGroupDefinition : IXsdSchemaComponent
{
    /// <summary>Gets the attribute uses.</summary>
    IReadOnlyList<IXsdAttributeUse> AttributeUses { get; }

    /// <summary>Gets the attribute wildcard, <see langword="null"/> when there is none.</summary>
    IXsdWildcard? AttributeWildcard { get; }
}
