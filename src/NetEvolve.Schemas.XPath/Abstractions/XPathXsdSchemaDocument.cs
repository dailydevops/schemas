namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>A schema document that the query supplies as an element node, serialized with the namespaces in scope.</summary>
internal sealed class XPathXsdSchemaDocument
{
    /// <summary>Initializes a new instance of the <see cref="XPathXsdSchemaDocument"/> class.</summary>
    /// <param name="text">The document.</param>
    /// <param name="baseUri">The base URI of the element, <see langword="null"/> for none.</param>
    internal XPathXsdSchemaDocument(string text, string? baseUri)
    {
        Text = text;
        BaseUri = baseUri;
    }

    /// <summary>Gets the document.</summary>
    internal string Text { get; }

    /// <summary>Gets the base URI of the element, <see langword="null"/> for none.</summary>
    internal string? BaseUri { get; }
}
