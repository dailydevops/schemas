namespace NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The namespace aliases of a stylesheet as a literal result element sees them while it compiles (XSLT 2.0 section 11.1.4, #35): a
/// namespace of the stylesheet is replaced by the namespace and the prefix of the result.
/// </summary>
internal interface IXsltNamespaceAliases
{
    /// <summary>Gets the replacement of a namespace.</summary>
    /// <param name="uri">The namespace of a name in the stylesheet.</param>
    /// <param name="resultPrefix">The prefix of the result when the result is <see langword="true"/>.</param>
    /// <param name="resultUri">The namespace of the result when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the namespace is aliased.</returns>
    bool TryGetResult(string uri, out string resultPrefix, out string resultUri);
}
