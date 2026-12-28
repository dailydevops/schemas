namespace NetEvolve.Schemas.Xsd.XPathSchema;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.Xsd.Validation.Tree;

/// <summary>A compiled XSD as the <see cref="IXPathDocumentValidator"/> of <c>fn:doc</c> and <c>document()</c>.</summary>
/// <remarks>
/// Limitations: strict validation only; <c>lax</c> and <c>use-xsi-schema-location</c> raise FODC0009 (#3145). Neither the resolver nor the
/// schema location hints of the validator builder are used, because the options of the load decide.
/// </remarks>
internal sealed class XsdDocumentValidator : IXPathDocumentValidator
{
    private readonly TreeValidator _tree;

    internal XsdDocumentValidator(TreeValidator tree) => _tree = tree;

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

        if (options.XsdValidation != XPathSchemaValidation.Strict || options.UseXsiSchemaLocation)
        {
            throw new XPathException("FODC0009", "Unsupported xsd-validation option of fn:doc or document.", null);
        }

        var validation = _tree.Validate(document.Document, false, cancellationToken);
        return validation.Result.IsValid ? new XPathValidatedDocument(validation.Document, validation) : null;
    }
}
