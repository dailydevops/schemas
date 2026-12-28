namespace NetEvolve.Schemas.XPath.Abstractions;

using System;
using NetEvolve.Schemas.Xml.Model;

/// <summary>A valid document as an <see cref="IXPathDocumentValidator"/> returns it: the annotated tree and its types.</summary>
public sealed class XPathValidatedDocument
{
    /// <summary>Initializes a new instance of the <see cref="XPathValidatedDocument"/> class.</summary>
    /// <param name="document">The annotated tree, with the schema defaults.</param>
    /// <param name="types">The type annotations and typed values of the nodes of <paramref name="document"/>.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public XPathValidatedDocument(XmlDocumentTree document, IXPathTypedDocument types)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(types);

        Document = document;
        Types = types;
    }

    /// <summary>Gets the annotated tree, which replaces the loaded document.</summary>
    public XmlDocumentTree Document { get; }

    /// <summary>Gets the types of the nodes of <see cref="Document"/>.</summary>
    public IXPathTypedDocument Types { get; }
}
