namespace NetEvolve.Schemas.XQuery.Api;

using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.XQuery.Flow.Validate;

/// <summary>An <see cref="IXQuerySchemaResolver"/> bound to the token of one compilation, so that the compiler passes a single value.</summary>
internal sealed class BoundSchemaResolver
{
    private readonly IXQuerySchemaResolver _resolver;
    private readonly CancellationToken _cancellationToken;
    private readonly List<ImportedSchemaDocument> _documents = [];

    /// <summary>Initializes a new instance of the <see cref="BoundSchemaResolver"/> class.</summary>
    /// <param name="resolver">The resolver of the host.</param>
    /// <param name="cancellationToken">The token of the compilation.</param>
    public BoundSchemaResolver(IXQuerySchemaResolver resolver, CancellationToken cancellationToken)
    {
        _resolver = resolver;
        _cancellationToken = cancellationToken;
    }

    /// <summary>Gets the schema documents that the host resolver returned for the <c>import schema</c> declarations of the compilation, in the order they were found and without repeats.</summary>
    /// <remarks>The list belongs to the compilation and is complete once the prolog is read, which precedes every expression. The <c>validate</c> expression of the main module reads it when it runs.</remarks>
    public IReadOnlyList<ImportedSchemaDocument> Documents => _documents;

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

    /// <summary>Keeps the document of an import for the <c>validate</c> expression; a text that is already kept is not kept twice, because a resolver that ignores the hints returns the same document for each of them.</summary>
    /// <param name="schemaSource">The text of the document.</param>
    /// <param name="targetNamespace">The target namespace of the import.</param>
    public void Keep(string schemaSource, string targetNamespace)
    {
        foreach (var kept in _documents)
        {
            if (string.Equals(kept.Text, schemaSource, System.StringComparison.Ordinal))
            {
                return;
            }
        }

        _documents.Add(new ImportedSchemaDocument(schemaSource, targetNamespace));
    }
}
