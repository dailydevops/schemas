namespace NetEvolve.Schemas.Xsd.Attributes.Declarations;

using System.Collections.Generic;

internal sealed partial class AttributeGroupDefinition : IXsdAttributeGroupDefinition
{
    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.AttributeGroup;

    IReadOnlyList<IXsdAttributeUse> IXsdAttributeGroupDefinition.AttributeUses => _uses;

    IXsdWildcard? IXsdAttributeGroupDefinition.AttributeWildcard => AttributeWildcard as IXsdWildcard;
}
