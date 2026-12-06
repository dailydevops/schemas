namespace NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Contracts;

// Limitation: the facet views carry no lexical value (see ).
internal sealed partial class SimpleTypeDefinition : IXsdSimpleTypeDefinition
{
    private IReadOnlyList<IXsdFacetConstraint>? _facetViews;

    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.SimpleType;

    IXsdTypeDefinition? IXsdTypeDefinition.BaseType => BaseType;

    XsdDerivationKinds IXsdTypeDefinition.Final => PsviMap.Derivation(Final);

    XsdSimpleTypeVariety IXsdSimpleTypeDefinition.Variety =>
        Variety switch
        {
            DatatypeVariety.List => XsdSimpleTypeVariety.List,
            DatatypeVariety.Union => XsdSimpleTypeVariety.Union,
            _ => XsdSimpleTypeVariety.Atomic,
        };

    IXsdSimpleTypeDefinition? IXsdSimpleTypeDefinition.ItemType => ItemType;

    IReadOnlyList<IXsdSimpleTypeDefinition> IXsdSimpleTypeDefinition.MemberTypes => MemberTypes;

    IReadOnlyList<IXsdFacetConstraint> IXsdSimpleTypeDefinition.Facets => _facetViews ??= FacetView.Of(Facets);
}
