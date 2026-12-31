namespace NetEvolve.Schemas.Xsd.XPathSchema;

using System;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;

/// <summary>A complex type definition of a compiled schema, seen through the internal <see cref="IXdmComplexTypeView"/> of the type annotation functions.</summary>
/// <remarks>It holds the definition and the provider that resolves the simple types it names, and no delegate, so it stays collectable with its schema set.</remarks>
internal sealed class XsdXPathComplexType : IXdmComplexTypeView
{
    private readonly ComplexTypeDefinition _definition;
    private readonly XsdXPathSchemaProvider _provider;

    internal XsdXPathComplexType(ComplexTypeDefinition definition, XsdXPathSchemaProvider provider)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(provider);

        _definition = definition;
        _provider = provider;
    }

    /// <inheritdoc />
    public XPathQName Name => _definition.Name;

    /// <inheritdoc />
    public object Identity => _definition;

    /// <inheritdoc />
    public string Variety =>
        _definition.ContentKind switch
        {
            ComplexContentKind.Empty => "empty",
            ComplexContentKind.Simple => "simple",
            ComplexContentKind.ElementOnly => "element-only",
            _ => "mixed",
        };

    /// <inheritdoc />
    public XdmTypeRef BaseType => _provider.ReferenceTo(_definition.BaseType);

    /// <inheritdoc />
    public XdmTypeRef SimpleContentType =>
        _definition.ContentKind == ComplexContentKind.Simple
            ? _provider.ReferenceTo(_definition.SimpleContentType)
            : default;
}
