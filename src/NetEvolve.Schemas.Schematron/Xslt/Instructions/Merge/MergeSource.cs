namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Merge;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

/// <summary>One compiled <c>xsl:merge-source</c>: its optional name, the expressions that select its inputs, and its merge keys.</summary>
internal sealed class MergeSource(
    string? name,
    QueryExpression? forEachItem,
    QueryExpression? forEachSource,
    QueryExpression? loader,
    string? invalidCode,
    QueryExpression select,
    bool sortBeforeMerge,
    XsltSortKey[] keys
)
{
    /// <summary>Gets the name, or <see langword="null"/> when the source has none.</summary>
    internal string? Name { get; } = name;

    /// <summary>Gets <c>for-each-item</c>: every item is a merge input of its own, or <see langword="null"/> for one input.</summary>
    internal QueryExpression? ForEachItem { get; } = forEachItem;

    /// <summary>Gets <c>for-each-source</c>: every URI is loaded as a document and is a merge input of its own, or <see langword="null"/>.</summary>
    internal QueryExpression? ForEachSource { get; } = forEachSource;

    /// <summary>Gets <c>document(.)</c>, evaluated with every URI of <see cref="ForEachSource"/> as the context item, or <see langword="null"/>.</summary>
    internal QueryExpression? Loader { get; } = loader;

    /// <summary>Gets the error code that an invalid document of <see cref="Loader"/> ends in (<c>validation</c>), or <see langword="null"/> for none.</summary>
    internal string? InvalidCode { get; } = invalidCode;

    /// <summary>Gets <see langword="select"/>, evaluated once per input; its items are the input sequence.</summary>
    internal QueryExpression Select { get; } = select;

    /// <summary>Gets a value indicating whether the input is sorted by the keys before it is merged.</summary>
    internal bool SortBeforeMerge { get; } = sortBeforeMerge;

    /// <summary>Gets the merge keys, the primary key first.</summary>
    internal XsltSortKey[] Keys { get; } = keys;

    /// <summary>Gets or sets how the input is read while the merge runs (#2509), or <see langword="null"/> when it is read as a whole.</summary>
    internal StreamedMergeSource? Streamed { get; set; }
}

/// <summary>
/// A merge source that is read while the merge runs: the expression that turns a URI of <c>for-each-source</c> into the absolute URI
/// of the resource, and the depth of the elements that <c>select</c> reads burst by burst.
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
