#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

using System.Collections.Generic;

/// <summary>A model group.</summary>
public interface IXsdModelGroup : IXsdSchemaComponent
{
    /// <summary>Gets the compositor.</summary>
    XsdCompositor Compositor { get; }

    /// <summary>Gets the particles.</summary>
    IReadOnlyList<IXsdParticle> Particles { get; }
}
