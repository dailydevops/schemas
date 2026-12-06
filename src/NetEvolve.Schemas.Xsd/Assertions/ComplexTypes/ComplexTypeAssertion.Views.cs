namespace NetEvolve.Schemas.Xsd.Assertions.ComplexTypes;

using NetEvolve.Schemas.XPath.Api;

internal sealed partial class ComplexTypeAssertion : IXsdAssertion
{
    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.Assertion;

    XPathQName IXsdSchemaComponent.Name => default;
}
