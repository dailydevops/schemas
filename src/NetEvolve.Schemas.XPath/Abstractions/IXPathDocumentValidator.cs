namespace NetEvolve.Schemas.XPath.Abstractions;

using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Model;

/// <summary>
/// Validates the documents that <c>fn:doc</c> and <c>document()</c> load with an <c>xsd-validation</c> option; a host assigns it to
/// <see cref="XPathHostSlots.DocumentValidator"/>. Without one, a load that asks for validation raises FODC0009.
/// </summary>
/// <remarks>The implementation is thread-safe when the host shares it between contexts.</remarks>
public interface IXPathDocumentValidator
{
    /// <summary>Validates a loaded document against the schema of the validator.</summary>
    /// <param name="document">The document, after DTD validation, XInclude, and whitespace stripping.</param>
    /// <param name="options">The options of the load; <see cref="XPathDocumentLoadOptions.XsdValidation"/> is not <see cref="XPathSchemaValidation.Skip"/>.</param>
    /// <param name="hintResolver">The resolver of schema location hints, <see langword="null"/> unless <see cref="XPathDocumentLoadOptions.UseXsiSchemaLocation"/> is set; without <c>trust-external</c> it denies every request.</param>
    /// <param name="cancellationToken">The token of the evaluation.</param>
    /// <returns>The annotated document, <see langword="null"/> when the document is not valid (FODC0014).</returns>
    XPathValidatedDocument? Validate(
        XmlDocumentTree document,
        XPathDocumentLoadOptions options,
        IResourceResolver? hintResolver,
        CancellationToken cancellationToken
    );
}
