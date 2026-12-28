namespace NetEvolve.Schemas.Xsd.XPathSchema;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Validation.Tree;

/// <summary>A compiled XSD as the <see cref="IXPathDocumentValidator"/> of <c>fn:doc</c> and <c>document()</c>.</summary>
/// <remarks>
/// Neither the resolver nor the schema location hints setting of the validator builder are used, because the options of the load decide: hints
/// are followed only with <c>use-xsi-schema-location</c>, through the resolver of the load, and an unusable hint makes the document invalid.
/// Limitations: a type that only a hinted schema defines cannot be named in an expression.
/// </remarks>
internal sealed class XsdDocumentValidator : IXPathDocumentValidator
{
    private readonly TreeValidator _tree;
    private readonly XsdSchemaSet _set;

    internal XsdDocumentValidator(TreeValidator tree, XsdSchemaSet set)
    {
        _tree = tree;
        _set = set;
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
