namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Merge;

using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// A merge source that is read while the merge runs: the expression that turns a URI of <c>for-each-source</c> into the absolute URI
/// of the resource, and the depth of the elements that <see langword="select"/> reads burst by burst.
/// </summary>
/// <param name="uri">The expression, evaluated with the URI as the context item.</param>
/// <param name="depth">The depth of the elements of a burst.</param>
internal sealed class StreamedMergeSource(QueryExpression uri, int depth)
{
    /// <summary>Gets the expression that gives the absolute URI.</summary>
    internal QueryExpression Uri { get; } = uri;

    /// <summary>Gets the depth of the elements of a burst, one for the document element.</summary>
    internal int Depth { get; } = depth;
}
