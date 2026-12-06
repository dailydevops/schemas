namespace NetEvolve.Schemas.Xsd.Notations;

internal sealed partial class NotationDeclaration : IXsdNotation
{
    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.Notation;

    string? IXsdNotation.SystemIdentifier => SystemId;

    string? IXsdNotation.PublicIdentifier => PublicId;
}
