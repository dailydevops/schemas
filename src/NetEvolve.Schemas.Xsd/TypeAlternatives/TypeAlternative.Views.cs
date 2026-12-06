namespace NetEvolve.Schemas.Xsd.TypeAlternatives;

using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;

internal sealed partial class TypeAlternative : IXsdTypeAlternative
{
    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.TypeAlternative;

    string? IXsdTypeAlternative.Test => Test?.Source;

    IXsdTypeDefinition IXsdTypeAlternative.TypeDefinition =>
        TypeDefinition as IXsdTypeDefinition ?? ComplexTypeDefinition.AnyType;
}
