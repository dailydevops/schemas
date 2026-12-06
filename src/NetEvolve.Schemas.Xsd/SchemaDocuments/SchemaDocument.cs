namespace NetEvolve.Schemas.Xsd.SchemaDocuments;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xsd.Contracts;

/// <summary>A parsed schema document: the document base URI and the located root element.</summary>
internal sealed class SchemaDocument
{
    internal SchemaDocument(
        string? baseUri,
        SchemaSyntaxNode? root,
        XmlDiagnostic? readError,
        bool isComplete,
        IReadOnlyList<(DocumentLocation Location, bool IsEmpty)>? invalidLanguages = null
    )
    {
        BaseUri = baseUri;
        Root = root;
        ReadError = readError;
        IsComplete = isComplete;
        InvalidLanguages = invalidLanguages ?? [];
    }

    /// <summary>Gets the document base URI, <see langword="null"/> when the caller gave none.</summary>
    internal string? BaseUri { get; }

    /// <summary>Gets the <c>schema</c> element, <see langword="null"/> when the root was rejected or the input ended early.</summary>
    internal SchemaSyntaxNode? Root { get; }

    /// <summary>Gets the error of the reader, <see langword="null"/> when it reported none.</summary>
    internal XmlDiagnostic? ReadError { get; }

    /// <summary>Gets a value indicating whether the reader reached the end of the document.</summary>
    internal bool IsComplete { get; }

    /// <summary>Gets the locations of the <c>xml:lang</c> attributes of <c>appinfo</c> and <c>documentation</c> that are not an <c>xs:language</c> and whether the value is the empty string; XSD 1.0 rejects all of them (#1179), XSD 1.1 only the non-empty ones.</summary>
    internal IReadOnlyList<(DocumentLocation Location, bool IsEmpty)> InvalidLanguages { get; }
}
