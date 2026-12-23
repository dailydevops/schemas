namespace NetEvolve.Schemas.XQuery.Syntax;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Base of the clauses of a FLWOR expression (for, let, where, and order by); the FLWOR work packages derive their clauses from it.</summary>
internal abstract class FlworClause
{
    /// <summary>Initializes a new instance of the <see cref="FlworClause"/> class.</summary>
    /// <param name="location">The offset and length of the clause in the query text.</param>
    protected FlworClause(SourceSpan location) => Location = location;

    /// <summary>Gets the offset and length of the clause in the query text.</summary>
    public SourceSpan Location { get; }
}
