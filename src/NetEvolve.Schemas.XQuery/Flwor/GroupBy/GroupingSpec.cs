namespace NetEvolve.Schemas.XQuery.Flwor.GroupBy;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>One grouping spec of a <c>group by</c> clause (XQuery 3.0, section 3.12.4): the grouping variable, its key expression, an optional type declaration, and an optional collation.</summary>
internal sealed class GroupingSpec
{
    /// <summary>Initializes a new instance of the <see cref="GroupingSpec"/> class.</summary>
    /// <param name="location">The offset and length of the spec in the query text.</param>
    /// <param name="name">The name of the grouping variable.</param>
    /// <param name="type">The declared type of the key, or <see langword="null"/>.</param>
    /// <param name="key">The key expression; for a spec without <c>:=</c> a reference to the variable of the same name.</param>
    /// <param name="bindsKey"><see langword="true"/> when the spec has <c>:=</c> and an expression, <see langword="false"/> when it names a variable that is already in scope.</param>
    /// <param name="collation">The collation URI as written, or <see langword="null"/> for the default collation.</param>
    public GroupingSpec(
        SourceSpan location,
        QualifiedName name,
        SequenceType? type,
        Expression key,
        bool bindsKey,
        string? collation
    )
    {
        Location = location;
        Name = name;
        Type = type;
        Key = key;
        BindsKey = bindsKey;
        Collation = collation;
    }

    /// <summary>Gets the offset and length of the spec in the query text.</summary>
    public SourceSpan Location { get; }

    /// <summary>Gets the name of the grouping variable.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the declared type of the key, or <see langword="null"/>.</summary>
    public SequenceType? Type { get; }

    /// <summary>Gets the key expression.</summary>
    public Expression Key { get; }

    /// <summary>Gets a value indicating whether the spec has <c>:=</c> and an expression; otherwise the variable must already be in scope (XQST0094).</summary>
    public bool BindsKey { get; }

    /// <summary>Gets the collation URI as written, or <see langword="null"/> for the default collation.</summary>
    public string? Collation { get; }
}
