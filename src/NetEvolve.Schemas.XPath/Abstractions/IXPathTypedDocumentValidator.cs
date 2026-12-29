namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>
/// A <see cref="IXPathDocumentValidator"/> that can also validate the document element against a named type (<c>xsd-validation</c> mode
/// <c>type Q{uri}local</c>, and the <c>type</c> attribute of <c>xsl:source-document</c>). The options of such a load carry the type in
/// <see cref="XPathDocumentLoadOptions.XsdType"/>. A validator that does not implement this interface never sees a load with a type: it is
/// FODC0009, and the load is never treated as a plain strict validation.
/// </summary>
internal interface IXPathTypedDocumentValidator : IXPathDocumentValidator
{
    /// <summary>Tells whether the schema defines a simple or complex type, or a built-in type, of an expanded name.</summary>
    /// <param name="namespaceName">The namespace of the type; empty for none.</param>
    /// <param name="localName">The local name of the type.</param>
    /// <returns><see langword="true"/> when the type is known.</returns>
    bool HasType(string namespaceName, string localName);
}
