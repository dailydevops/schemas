namespace NetEvolve.Schemas.Xsd.Attributes.Declarations;

using NetEvolve.Schemas.Xsd.Contracts;

internal sealed partial class AttributeDeclaration : IXsdAttributeDeclaration
{
    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.AttributeDeclaration;

    IXsdSimpleTypeDefinition IXsdAttributeDeclaration.TypeDefinition => PsviMap.Required(TypeDefinition);

    XsdValueConstraint IXsdAttributeDeclaration.ValueConstraint => ConstraintView(ValueConstraint);

    internal static XsdValueConstraint ConstraintView(AttributeValueConstraint constraint) =>
        constraint.Kind == AttributeValueConstraintKind.None
            ? default
            : new XsdValueConstraint((XsdValueConstraintKind)(int)constraint.Kind, constraint.Value ?? string.Empty);
}
