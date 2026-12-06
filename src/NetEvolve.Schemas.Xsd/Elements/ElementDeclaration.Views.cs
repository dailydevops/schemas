namespace NetEvolve.Schemas.Xsd.Elements;

using System.Collections.Generic;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Contracts;

internal sealed partial class ElementDeclaration : IXsdElementDeclaration
{
    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.ElementDeclaration;

    // An element without a type is an error that the resolver reported; a view that outlives it reads as xs:anyType, as the substitution does.
    IXsdTypeDefinition IXsdElementDeclaration.TypeDefinition =>
        TypeDefinition as IXsdTypeDefinition ?? ComplexTypeDefinition.AnyType;

    XsdValueConstraint IXsdElementDeclaration.ValueConstraint =>
        ValueConstraint.Kind == ElementValueConstraintKind.None
            ? default
            : new XsdValueConstraint((XsdValueConstraintKind)(int)ValueConstraint.Kind, ValueConstraint.Value);

    XsdDerivationKinds IXsdElementDeclaration.Block => PsviMap.Derivation(Block);

    XsdDerivationKinds IXsdElementDeclaration.Final => PsviMap.Derivation(Final);

    IReadOnlyList<IXsdElementDeclaration> IXsdElementDeclaration.SubstitutionGroupAffiliations
    {
        get
        {
            var heads = new List<IXsdElementDeclaration>(_heads.Length);
            for (var i = 0; i < _heads.Length; i++)
            {
                if (_heads[i] is { } head)
                {
                    heads.Add(head);
                }
            }

            return heads;
        }
    }

    IReadOnlyList<IXsdIdentityConstraint> IXsdElementDeclaration.IdentityConstraints => _constraints;

    IXsdTypeTable? IXsdElementDeclaration.TypeTable => TypeTable;
}
