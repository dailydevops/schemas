namespace NetEvolve.Schemas.XQuery.Flwor.OrderBy;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>One order spec of an <c>order by</c> clause (XQuery 1.0, section 3.8.3): the key expression and its modifiers.</summary>
internal sealed class OrderSpec
{
    /// <summary>Initializes a new instance of the <see cref="OrderSpec"/> class.</summary>
    /// <param name="location">The offset and length of the spec in the query text.</param>
    /// <param name="key">The key expression.</param>
    /// <param name="descending">Whether the spec says <see langword="descending"/>.</param>
    /// <param name="emptyGreatest"><see langword="true"/> for <c>empty greatest</c>, <see langword="false"/> for <c>empty least</c>, <see langword="null"/> when the spec says neither and the default order applies.</param>
    /// <param name="collation">The collation URI as written, or <see langword="null"/> for the default collation.</param>
    public OrderSpec(SourceSpan location, Expression key, bool descending, bool? emptyGreatest, string? collation)
    {
        Location = location;
        Key = key;
        Descending = descending;
        EmptyGreatest = emptyGreatest;
        Collation = collation;
    }

    /// <summary>Gets the offset and length of the spec in the query text.</summary>
    public SourceSpan Location { get; }

    /// <summary>Gets the key expression.</summary>
    public Expression Key { get; }

    /// <summary>Gets a value indicating whether the spec says <see langword="descending"/>.</summary>
    public bool Descending { get; }

    /// <summary>Gets whether an empty key is the greatest value, or <see langword="null"/> for the default order of empty sequences.</summary>
    public bool? EmptyGreatest { get; }

    /// <summary>Gets the collation URI as written, or <see langword="null"/> for the default collation.</summary>
    public string? Collation { get; }
}
