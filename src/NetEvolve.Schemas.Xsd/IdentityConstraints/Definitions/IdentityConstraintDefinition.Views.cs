namespace NetEvolve.Schemas.Xsd.IdentityConstraints.Definitions;

internal sealed partial class IdentityConstraintDefinition : IXsdIdentityConstraint
{
    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.IdentityConstraint;

    XsdIdentityConstraintCategory IXsdIdentityConstraint.Category =>
        ConstraintKind switch
        {
            IdentityConstraintKind.Unique => XsdIdentityConstraintCategory.Unique,
            IdentityConstraintKind.Key => XsdIdentityConstraintCategory.Key,
            _ => XsdIdentityConstraintCategory.KeyRef,
        };

    IXsdIdentityConstraint? IXsdIdentityConstraint.ReferencedKey => ReferencedConstraint;
}
