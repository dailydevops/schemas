namespace NetEvolve.Schemas.Xsd.XPathSchema;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;

/// <summary>A global element declaration as <c>schema-element()</c> reads it.</summary>
/// <remarks>Limitation: of several substitution group heads (XSD 1.1) only the first is reported.</remarks>
internal sealed class XsdXPathElementDeclaration : IXdmElementDeclaration
{
    private const int MaxDerivationDepth = 128;

    private readonly ElementDeclaration _declaration;
    private readonly IXsdComponent _type;

    private readonly XsdXPathSchemaProvider _provider;

    internal XsdXPathElementDeclaration(ElementDeclaration declaration, XsdXPathSchemaProvider provider)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(provider);

        _provider = provider;

        _declaration = declaration;
        _type = declaration.TypeDefinition ?? ComplexTypeDefinition.AnyType;
    }

    public XPathQName Name => _declaration.Name;

    public XPathQName TypeName => _type.Name;

    public bool IsNillable => _declaration.IsNillable;

    public XPathQName? SubstitutionGroupHead => _declaration.Head?.Name;

    public bool BlocksSubstitution => (_declaration.Block & XsdDerivationMethod.Substitution) != 0;

    public bool HasComplexType =>
        _type is ComplexTypeDefinition && !ReferenceEquals(_type, ComplexTypeDefinition.AnyType);

    public bool HasSimpleType => _type is SimpleTypeDefinition;

    public XdmTypeId SimpleHandle =>
        _type is SimpleTypeDefinition simple && _provider.TryGetHandle(simple, out var id) ? id : default;

    public bool AcceptsType(IXdmComplexTypeView nodeType)
    {
        var current = nodeType.Identity as ComplexTypeDefinition;
        for (var i = 0; current is not null && i < MaxDerivationDepth; i++)
        {
            if (ReferenceEquals(current, _type))
            {
                return true;
            }

            current = current.BaseType as ComplexTypeDefinition;
        }

        return false;
    }
}
