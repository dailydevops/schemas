namespace NetEvolve.Schemas.Xsd.Elements;

internal sealed partial class ModelGroupDefinition : IXsdModelGroupDefinition
{
    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.ModelGroupDefinition;

    IXsdModelGroup IXsdModelGroupDefinition.ModelGroup => ModelGroup;
}
