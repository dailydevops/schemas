namespace NetEvolve.Schemas.Xsd.Elements;

using System.Collections.Generic;

internal sealed partial class ModelGroup : IXsdModelGroup
{
    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.ModelGroup;

    XsdCompositor IXsdModelGroup.Compositor =>
        Compositor switch
        {
            ModelGroupCompositor.Sequence => XsdCompositor.Sequence,
            ModelGroupCompositor.Choice => XsdCompositor.Choice,
            _ => XsdCompositor.All,
        };

    IReadOnlyList<IXsdParticle> IXsdModelGroup.Particles => Particles;
}
