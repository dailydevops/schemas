namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

/// <summary>The key of an attribute in <see cref="StxEvaluationContext.Attributes"/>: the namespace name and the local name, never the prefix of an instance.</summary>
internal static class StxAttributeKey
{
    /// <summary>The namespace name of the prefix <c>xml</c>.</summary>
    internal const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    /// <summary>Builds the key of an attribute.</summary>
    /// <param name="namespaceUri">The namespace name, or an empty string or <see langword="null"/> for none.</param>
    /// <param name="localName">The local name.</param>
    /// <returns>The local name for an attribute without a namespace, otherwise <c>{namespace}local</c>.</returns>
    internal static string Of(string? namespaceUri, string localName) =>
        string.IsNullOrEmpty(namespaceUri) ? localName : "{" + namespaceUri + "}" + localName;
}
