namespace NetEvolve.Schemas.Xsd.Attributes.Declarations;

internal sealed partial class AttributeUse : IXsdAttributeUse
{
    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.AttributeUse;

    bool IXsdAttributeUse.IsRequired => Required;

    IXsdAttributeDeclaration IXsdAttributeUse.AttributeDeclaration => Declaration;

    XsdValueConstraint IXsdAttributeUse.ValueConstraint => AttributeDeclaration.ConstraintView(ValueConstraint);
}
