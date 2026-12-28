namespace NetEvolve.Schemas.Xsd.XPathSchema;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using NetEvolve.Schemas.Xsd.Validation.Core;
using NetEvolve.Schemas.Xsd.Validation.Tree;

/// <summary>The simple types of a compiled schema set as an <see cref="IXPathSchemaProvider"/>, and the set as the validator of loaded documents.</summary>
/// <remarks>
/// The set is immutable and read from many threads, so the provider is thread-safe and answers the same for the same name for as long as
/// it lives. It holds the set, the assessor, and the tree validator of one validator only, so one provider per validator is shared and collects with it. Limitations: only named
/// simple types are in scope; the built-in types of the XML Schema namespace are resolved by the XPath engine and are not found here.
/// </remarks>
internal sealed class XsdXPathSchemaProvider : IXPathSchemaProvider, IXPathTypedDocumentValidator
{
    private const string SchemaNamespace = "http://www.w3.org/2001/XMLSchema";

    private readonly XsdSchemaSet _set;
    private readonly ISimpleValueAssessor _assessor;
    private readonly XsdDocumentValidator _validator;

    internal XsdXPathSchemaProvider(XsdSchemaSet set, ISimpleValueAssessor assessor, TreeValidator tree)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(assessor);

        _set = set;
        _assessor = assessor;
        _validator = new XsdDocumentValidator(tree, set);
    }

    /// <inheritdoc />
    /// <remarks>The simple and complex types share one symbol space, and the built-in types of the XML Schema namespace are in it.</remarks>
    public bool HasType(string namespaceName, string localName)
    {
        ArgumentNullException.ThrowIfNull(namespaceName);
        ArgumentNullException.ThrowIfNull(localName);

        return _set.TryGet(XsdComponentKind.SimpleType, new XPathQName(namespaceName, localName), out _);
    }

    /// <inheritdoc />
    public XPathValidatedDocument? Validate(
        XmlDocumentTree document,
        XPathDocumentLoadOptions options,
        IResourceResolver? hintResolver,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        return _validator.Validate(document, options, hintResolver, cancellationToken);
    }

    /// <inheritdoc />
    public bool TryGetSimpleType(in XPathQName name, out IXPathSchemaType? type)
    {
        type = null;
        if (
            string.Equals(name.NamespaceName, SchemaNamespace, StringComparison.Ordinal)
            || !_set.TryGet(XsdComponentKind.SimpleType, name, out var component)
            || component is not SimpleTypeDefinition definition
        )
        {
            return false;
        }

        type = new XsdXPathSimpleType(definition, _assessor);
        return true;
    }

    /// <inheritdoc />
    /// <remarks>Limitation: element declarations are not exposed yet (#2306).</remarks>
    public bool TryGetElementDeclaration(in XPathQName name, out IXPathElementDeclaration? declaration)
    {
        declaration = null;
        return false;
    }

    /// <inheritdoc />
    /// <remarks>Limitation: attribute declarations are not exposed yet (#2306).</remarks>
    public bool TryGetAttributeDeclaration(in XPathQName name, out IXPathAttributeDeclaration? declaration)
    {
        declaration = null;
        return false;
    }
}
