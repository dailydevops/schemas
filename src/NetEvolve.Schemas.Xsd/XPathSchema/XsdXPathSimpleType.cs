namespace NetEvolve.Schemas.Xsd.XPathSchema;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using NetEvolve.Schemas.Xsd.Validation.Core;

/// <summary>A simple type definition of a compiled schema, seen through <see cref="IXPathSchemaType"/>.</summary>
/// <remarks>It holds the definition and the assessor of the validator, which are immutable data, and no delegate, so it stays collectable with its schema set.</remarks>
internal sealed class XsdXPathSimpleType : IXPathSchemaType
{
    private static readonly XPathQName AnySimpleType = new(SchemaNamespace, "anySimpleType");
    private const string SchemaNamespace = "http://www.w3.org/2001/XMLSchema";

    private readonly SimpleTypeDefinition _definition;
    private readonly ISimpleValueAssessor _assessor;

    internal XsdXPathSimpleType(SimpleTypeDefinition definition, ISimpleValueAssessor assessor)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(assessor);

        _definition = definition;
        _assessor = assessor;
    }

    /// <inheritdoc />
    public XPathQName Name => _definition.Name;

    /// <inheritdoc />
    public XPathSchemaTypeVariety Variety =>
        _definition.Variety switch
        {
            DatatypeVariety.List => XPathSchemaTypeVariety.List,
            DatatypeVariety.Union => XPathSchemaTypeVariety.Union,
            _ => XPathSchemaTypeVariety.Atomic,
        };

    /// <inheritdoc />
    /// <remarks>A list or union type derives from <c>xs:anySimpleType</c>; an anonymous base type has no name and reports it too.</remarks>
    public XPathQName BaseTypeName =>
        _definition.BaseType is { IsAnonymous: false } baseType ? baseType.Name : AnySimpleType;

    /// <inheritdoc />
    /// <remarks>Limitation: an anonymous item type has no name that the XPath engine could look up, so the list type is not in scope there.</remarks>
    public XPathQName? ItemTypeName =>
        _definition is { Variety: DatatypeVariety.List, ItemType: { IsAnonymous: false } item } ? item.Name : null;

    /// <inheritdoc />
    /// <remarks>
    /// Limitation: an anonymous member type has no name that the XPath engine could look up, so the union type is not in scope there; the
    /// name of an anonymous member is the default name, which the provider does not define.
    /// </remarks>
    public IReadOnlyList<XPathQName> MemberTypeNames
    {
        get
        {
            if (_definition.Variety != DatatypeVariety.Union)
            {
                return [];
            }

            var members = _definition.MemberTypes;
            var names = new XPathQName[members.Count];
            for (var i = 0; i < names.Length; i++)
            {
                names[i] = members[i].Name;
            }

            return names;
        }
    }

    /// <inheritdoc />
    public bool TryValidate(string lexical, out string normalized)
    {
        ArgumentNullException.ThrowIfNull(lexical);

        var mode = DescriptorValueAssessor.WhiteSpaceOf(_definition);
        var text = Xml.Datatypes.Core.WhitespaceNormalizer.Apply(lexical.AsSpan(), mode, out var rented);
        try
        {
            normalized = text.Length == lexical.Length ? lexical : text.ToString();
            return _assessor.Assess(_definition, text, out _).IsValid;
        }
        finally
        {
            rented?.Dispose();
        }
    }
}
