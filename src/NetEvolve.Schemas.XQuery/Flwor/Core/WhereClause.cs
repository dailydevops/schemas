namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A <see langword="where"/> clause (XQuery 1.0, section 3.8.2): the tuples for which the effective boolean value of the condition is true go on.</summary>
internal sealed class WhereClause : FlworCoreClause
{
    /// <summary>Initializes a new instance of the <see cref="WhereClause"/> class.</summary>
    /// <param name="location">The offset and length of the clause in the query text.</param>
    /// <param name="condition">The condition.</param>
    public WhereClause(SourceSpan location, Expression condition)
        : base(location) => Condition = condition;

    /// <summary>Gets the condition.</summary>
    public Expression Condition { get; }

    /// <inheritdoc />
    public override int Rank => WhereRank;

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Nodes => [Condition];

    /// <inheritdoc />
    public override FlworStage Lower(LoweringContext context, Func<FlworStage> lowerRest)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(lowerRest);

        return new WhereStage(context.Lower(Condition), lowerRest());
    }
}
