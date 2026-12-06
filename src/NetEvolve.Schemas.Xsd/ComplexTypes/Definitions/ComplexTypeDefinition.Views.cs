namespace NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;

using System.Collections.Generic;
using NetEvolve.Schemas.Xsd.Assertions.ComplexTypes;
using NetEvolve.Schemas.Xsd.Contracts;

internal sealed partial class ComplexTypeDefinition : IXsdComplexTypeDefinition
{
    private ComplexTypeAssertions? _assertions;

    // The compilation keeps the assertions apart from the type; it hands them to the types that declare one, so the view can read them.
    internal void BindAssertions(ComplexTypeAssertions assertions) => _assertions = assertions;

    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.ComplexType;

    IXsdTypeDefinition? IXsdTypeDefinition.BaseType => BaseType as IXsdTypeDefinition;

    XsdDerivationKinds IXsdTypeDefinition.Final => PsviMap.Derivation(Final);

    XsdDerivationKinds IXsdComplexTypeDefinition.Block => PsviMap.Derivation(Block);

    XsdDerivationKinds IXsdComplexTypeDefinition.DerivationMethod => PsviMap.Derivation(DerivationMethod);

    XsdContentKind IXsdComplexTypeDefinition.ContentKind => (XsdContentKind)(int)ContentKind;

    IXsdParticle? IXsdComplexTypeDefinition.ContentParticle => ContentParticle;

    IXsdSimpleTypeDefinition? IXsdComplexTypeDefinition.SimpleContentType => SimpleContentType;

    IReadOnlyList<IXsdAttributeUse> IXsdComplexTypeDefinition.AttributeUses => _uses;

    IXsdWildcard? IXsdComplexTypeDefinition.AttributeWildcard => AttributeWildcard as IXsdWildcard;

    // The assertions of a type are its own and those of its base types; the first type of the chain that the compilation bound knows them all.
    IReadOnlyList<IXsdAssertion> IXsdComplexTypeDefinition.Assertions
    {
        get
        {
            for (var type = this; type is not null; type = type.BaseType as ComplexTypeDefinition)
            {
                if (type._assertions is { } assertions)
                {
                    return assertions.Of(this);
                }

                if (ReferenceEquals(type.BaseType, type))
                {
                    break;
                }
            }

            return [];
        }
    }
}
