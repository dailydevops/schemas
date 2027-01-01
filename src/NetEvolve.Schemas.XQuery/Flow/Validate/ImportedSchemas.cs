namespace NetEvolve.Schemas.XQuery.Flow.Validate;

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>The schemas of the <c>import schema</c> declarations of one compilation: the documents that the host resolver returned, and, when the host opted in to schema types, the schema that its validator compiled from them.</summary>
internal sealed class ImportedSchemas
{
    // A validator compiles the same documents to one schema that is shared by the compilations of its host: every schema
    // gives its types handles in the process-wide type registry, so a schema per compilation would grow the registry without bound (#3727).
    // The cache is keyed by the validator instance (a schema of one validator is never handed to another) and by the exact
    // text of the documents, and it is bounded; the schema is thread-safe and holds no state of a compilation.
    private const int MaxSchemasPerValidator = 32;

    private static readonly ConditionalWeakTable<IXPathSchemaAssemblingValidator, SchemaCache> Cache = new();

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

        var key = KeyOf(_documents);
        var cache = Cache.GetValue(validator, static _ => new SchemaCache());
        Compiled = cache.GetOrCompile(key, () => Assemble(validator, cancellationToken));
        return Compiled is not null;
    }

    private IXPathTypedSchema? Assemble(IXPathSchemaAssemblingValidator validator, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var schemas = new List<XPathXsdSchemaDocument>(_documents.Count);
        foreach (var document in _documents)
        {
            schemas.Add(new XPathXsdSchemaDocument(document.Text, null));
        }

        return validator.Assemble(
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
    }

    // The length of each text comes first, so two different lists of documents never give the same key.
    private static string KeyOf(List<ImportedSchemaDocument> documents)
    {
        var key = new StringBuilder();
        foreach (var document in documents)
        {
            _ = key.Append(document.Text.Length).Append(':').Append(document.Text);
        }

        return key.ToString();
    }

    private sealed class SchemaCache
    {
        private readonly object _gate = new();
        private readonly Dictionary<string, IXPathTypedSchema> _schemas = new(System.StringComparer.Ordinal);

        public IXPathTypedSchema? GetOrCompile(string key, System.Func<IXPathTypedSchema?> compile)
        {
            lock (_gate)
            {
                if (_schemas.TryGetValue(key, out var known))
                {
                    return known;
                }

                var schema = compile();
                if (schema is not null && _schemas.Count < MaxSchemasPerValidator)
                {
                    _schemas[key] = schema;
                }

                return schema;
            }
        }
    }
}
