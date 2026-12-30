namespace NetEvolve.Schemas.XPath.Abstractions;

using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// An <see cref="IXPathDocumentValidator"/> that can also assemble a schema from the options of <c>fn:xsd-validator</c>. The host assigns it to
/// <see cref="XPathHostSlots.DocumentValidator"/> like any document validator; <c>fn:xsd-validator</c> raises FODC0009 for a validator that does not
/// implement this interface. The validator itself is the imported schema of the query (<c>use-imported-schema</c>).
/// </summary>
/// <remarks>Internal until a second implementation is requested. The implementation is thread-safe.</remarks>
internal interface IXPathSchemaAssemblingValidator : IXPathDocumentValidator
{
    /// <summary>Assembles the schema once, so that the function it returns for the options validates any number of nodes with it.</summary>
    /// <param name="options">The options.</param>
    /// <param name="resolver">The resolver for schema documents that the assembly loads; it already applies <c>trust-external</c> and the resource limit. <see langword="null"/> refuses every request.</param>
    /// <param name="cancellationToken">The token of the evaluation.</param>
    /// <returns>The assembled schema, <see langword="null"/> when no valid and consistent schema can be assembled (FODC0015).</returns>
    IXPathAssembledSchema? Assemble(
        XPathXsdValidatorOptions options,
        IResourceResolver? resolver,
        CancellationToken cancellationToken
    );
}
