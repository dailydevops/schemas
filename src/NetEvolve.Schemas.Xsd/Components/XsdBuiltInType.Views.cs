namespace NetEvolve.Schemas.Xsd.Components;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Contracts;

// Limitation: the item type of a built-in list type is not exposed, and the facet views carry no lexical value (see ).
internal sealed partial class XsdBuiltInType : IXsdSimpleTypeDefinition
{
    private IReadOnlyList<IXsdFacetConstraint>? _facetViews;

    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.SimpleType;

    bool IXsdTypeDefinition.IsAnonymous => false;

    IXsdTypeDefinition? IXsdTypeDefinition.BaseType => BaseType as IXsdTypeDefinition;

    XsdDerivationKinds IXsdTypeDefinition.Final => XsdDerivationKinds.None;

    XsdSimpleTypeVariety IXsdSimpleTypeDefinition.Variety =>
        Descriptor?.Variety switch
        {
            DatatypeVariety.List => XsdSimpleTypeVariety.List,
            DatatypeVariety.Union => XsdSimpleTypeVariety.Union,
            _ => XsdSimpleTypeVariety.Atomic,
        };

    IXsdSimpleTypeDefinition? IXsdSimpleTypeDefinition.ItemType => null;

    IReadOnlyList<IXsdSimpleTypeDefinition> IXsdSimpleTypeDefinition.MemberTypes => [];

    IReadOnlyList<IXsdFacetConstraint> IXsdSimpleTypeDefinition.Facets =>
        _facetViews ??= Descriptor is null ? [] : FacetView.Of(Descriptor.Facets);
}
