namespace NetEvolve.Schemas.Schematron.Seams;

using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// Serves the subordinate documents of the <c>documents</c> attribute (#388) to the pattern evaluator: it loads a document by its
/// absolute URI and keeps it for the run, so a document that several patterns name is requested and parsed once.
/// </summary>
internal interface ISubordinateDocuments
{
    /// <summary>Loads a document, or returns the outcome of its earlier load.</summary>
    /// <param name="systemId">The absolute URI of the document, or the reference when it cannot be resolved.</param>
    /// <param name="root">The document node when the load succeeded.</param>
    /// <param name="problem">The problem when the load failed: a refused, missing, oversized, or malformed document.</param>
    /// <returns><see langword="true"/> when <paramref name="root"/> is the document.</returns>
    bool TryLoad(string systemId, out XmlNode root, out SchematronProblem problem);
}
