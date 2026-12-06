namespace NetEvolve.Schemas.Xsd.Elements;

using NetEvolve.Schemas.Xsd.Contracts;

// Limitation: an occurrence above  reads as ; an unbounded maximum reads as .
internal sealed partial class Particle : IXsdParticle
{
    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.Particle;

    int IXsdParticle.MinOccurs => (int)System.Math.Min(MinOccurs, int.MaxValue);

    int? IXsdParticle.MaxOccurs => MaxOccurs == Unbounded ? null : (int)System.Math.Min(MaxOccurs, int.MaxValue);

    IXsdSchemaComponent IXsdParticle.Term => PsviMap.Required(Term as IXsdSchemaComponent);
}
