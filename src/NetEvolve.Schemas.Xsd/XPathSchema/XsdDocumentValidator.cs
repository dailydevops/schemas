namespace NetEvolve.Schemas.Xsd.XPathSchema;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Validation.Assembly;
using NetEvolve.Schemas.Xsd.Validation.Tree;

/// <summary>A compiled XSD as the <see cref="IXPathDocumentValidator"/> of <c>fn:doc</c> and <c>document()</c>, and as the schema assembler of <c>fn:xsd-validator</c>.</summary>
/// <remarks>
/// Neither the resolver nor the schema location hints setting of the validator builder are used, because the options of the load decide: hints
/// are followed only with <c>use-xsi-schema-location</c>, through the resolver of the load, and an unusable hint makes the document invalid.
/// Limitations: a type that only a hinted schema defines cannot be named in an expression.
/// </remarks>
internal sealed class XsdDocumentValidator : IXPathSchemaAssemblingValidator, IXPathTypedDocumentValidator
{
    private readonly TreeValidator _tree;
    private readonly XsdSchemaSet _set;
    private readonly XsdValidator? _owner;

    internal XsdDocumentValidator(TreeValidator tree, XsdSchemaSet set, XsdValidator? owner = null)
    {
        _tree = tree;
        _set = set;
        _owner = owner;
    }

    /// <inheritdoc />
    public IXPathAssembledSchema? Assemble(
        XPathXsdValidatorOptions options,
        IResourceResolver? resolver,
        CancellationToken cancellationToken
    ) => _owner is null ? null : XsdSchemaAssembly.Assemble(_owner, options, resolver, cancellationToken);

    /// <inheritdoc />
    public bool HasType(string namespaceName, string localName) =>
        _set.TryGet(XsdComponentKind.SimpleType, new XPathQName(namespaceName, localName), out _);

    /// <inheritdoc />
    public XPathValidatedDocument? Validate(
        XmlDocumentTree document,
        XPathDocumentLoadOptions options,
        IResourceResolver? hintResolver,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);

        // The type of a type mode is known to the schema: the load checked it with HasType before it asked for the validation.
        IXsdComponent? rootType = null;
        if (options.XsdType is { } name && !_set.TryGet(XsdComponentKind.SimpleType, name, out rootType))
        {
            return null;
        }

        var validation = _tree.ValidateLoaded(
            document.Document,
            options.UseXsiSchemaLocation ? hintResolver : null,
            options.XsdValidation == XPathSchemaValidation.Lax,
            rootType,
            cancellationToken
        );
        return validation.Result.IsValid ? new XPathValidatedDocument(validation.Document, validation) : null;
    }
}
