namespace NetEvolve.Schemas.XQuery.Flow.Validate;

using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>The schemas of the <c>import schema</c> declarations of one compilation: the documents that the host resolver returned, and, when the host opted in to schema types, the schema that its validator compiled from them.</summary>
internal sealed class ImportedSchemas
{
    private readonly List<ImportedSchemaDocument> _documents = [];

    /// <summary>Initializes a new instance of the <see cref="ImportedSchemas"/> class.</summary>
    /// <param name="typeValidator">The validator that compiles the documents while the query is compiled, <see langword="null"/> when the host did not opt in to schema types.</param>
    public ImportedSchemas(IXPathDocumentValidator? typeValidator) => TypeValidator = typeValidator;

    /// <summary>Gets the documents in the order they were found and without repeats.</summary>
    public IReadOnlyList<ImportedSchemaDocument> Documents => _documents;

    /// <summary>Gets the validator that compiled the schema, <see langword="null"/> without the opt-in to schema types.</summary>
    public IXPathDocumentValidator? TypeValidator { get; }

    /// <summary>Gets the schema that was compiled from <see cref="Documents"/> for the types of the query, <see langword="null"/> until <see cref="Compile"/> made one.</summary>
    public IXPathTypedSchema? Compiled { get; private set; }

    /// <summary>Gets a value indicating whether the host opted in to schema types with a validator that can compile a schema.</summary>
    public bool CompilesTypes => TypeValidator is IXPathSchemaAssemblingValidator;

    /// <summary>Keeps the document of an import; a text that is already kept is not kept twice, because a resolver that ignores the hints returns the same document for each of them.</summary>
    /// <param name="schemaSource">The text of the document.</param>
    /// <param name="targetNamespace">The target namespace of the import.</param>
    /// <returns>The kept document.</returns>
    public ImportedSchemaDocument Keep(string schemaSource, string targetNamespace)
    {
        foreach (var kept in _documents)
        {
            if (string.Equals(kept.Text, schemaSource, System.StringComparison.Ordinal))
            {
                return kept;
            }
        }

        var document = new ImportedSchemaDocument(schemaSource, targetNamespace);
        _documents.Add(document);
        return document;
    }

    /// <summary>Compiles the documents on their own, with no resolver and no base URI, so that nothing beyond the documents the host returned is loaded.</summary>
    /// <param name="cancellationToken">The token of the compilation.</param>
    /// <returns><see langword="true"/> when there is a schema; <see langword="false"/> when the host did not opt in, there is no import, or the documents cannot be compiled on their own.</returns>
    public bool Compile(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_documents.Count == 0 || TypeValidator is not IXPathSchemaAssemblingValidator validator)
        {
            return false;
        }

        var schemas = new List<XPathXsdSchemaDocument>(_documents.Count);
        foreach (var document in _documents)
        {
            schemas.Add(new XPathXsdSchemaDocument(document.Text, null));
        }

        Compiled =
            validator.Assemble(
                new XPathXsdValidatorOptions
                {
                    UseImportedSchema = false,
                    Schemas = schemas,
                    Mode = XPathXsdMode.Lax,
                    ReturnTypedNode = true,
                    ReturnErrorDetails = true,
                },
                null,
                cancellationToken
            ) as IXPathTypedSchema;
        return Compiled is not null;
    }
}
