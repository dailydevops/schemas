namespace NetEvolve.Schemas.XQuery.Api;

using System.Threading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XQuery.Flow.Validate;

/// <summary>An <see cref="IXQuerySchemaResolver"/> bound to the token of one compilation, so that the compiler passes a single value.</summary>
internal sealed class BoundSchemaResolver
{
    private readonly IXQuerySchemaResolver _resolver;
    private readonly CancellationToken _cancellationToken;

    /// <summary>Initializes a new instance of the <see cref="BoundSchemaResolver"/> class.</summary>
    /// <param name="resolver">The resolver of the host.</param>
    /// <param name="cancellationToken">The token of the compilation.</param>
    /// <param name="typeValidator">The validator that compiles the imported documents for the types of the query, <see langword="null"/> when the host did not opt in to schema types.</param>
    public BoundSchemaResolver(
        IXQuerySchemaResolver resolver,
        CancellationToken cancellationToken,
        IXPathDocumentValidator? typeValidator = null
    )
    {
        _resolver = resolver;
        _cancellationToken = cancellationToken;
        Imports = new ImportedSchemas(typeValidator);
    }

    /// <summary>Gets the schemas of the imports of the compilation.</summary>
    public ImportedSchemas Imports { get; }

    /// <summary>Gets the token of the compilation.</summary>
    public CancellationToken Token => _cancellationToken;

    /// <summary>Asks the resolver for one schema document.</summary>
    /// <param name="targetNamespace">The target namespace, empty for none.</param>
    /// <param name="locationHint">The hint as written, <see langword="null"/> for none.</param>
    /// <param name="schemaSource">The text the host returned, <see langword="null"/> when it found none or returned no text.</param>
    /// <returns><see langword="true"/> when the host found a document.</returns>
    /// <exception cref="System.OperationCanceledException">The compilation is canceled.</exception>
    public bool TryResolve(string targetNamespace, string? locationHint, out string? schemaSource)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        return _resolver.TryResolve(targetNamespace, locationHint, _cancellationToken, out schemaSource);
    }

    /// <summary>Keeps the document of an import for the <c>validate</c> expression and for the types of the query.</summary>
    /// <param name="schemaSource">The text of the document.</param>
    /// <param name="targetNamespace">The target namespace of the import.</param>
    /// <returns>The kept document.</returns>
    public ImportedSchemaDocument Keep(string schemaSource, string targetNamespace) =>
        Imports.Keep(schemaSource, targetNamespace);
}
