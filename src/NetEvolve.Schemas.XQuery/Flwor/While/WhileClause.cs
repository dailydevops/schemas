#pragma warning disable CA1716 // Folder-mandated namespace (NE0002) collides with the VB keyword
namespace NetEvolve.Schemas.XQuery.Flwor.While;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// A <see langword="while"/> clause (XQuery 4.0, "While Clause"): the tuples go on while the effective boolean value of the condition is true; the first tuple for which it is false
/// and every tuple after it leave the stream.
/// </summary>
internal sealed class WhileClause : FlworCoreClause
{
    /// <summary>Initializes a new instance of the <see cref="WhileClause"/> class.</summary>
    /// <param name="location">The offset and length of the clause in the query text.</param>
    /// <param name="condition">The condition.</param>
    public WhileClause(SourceSpan location, Expression condition)
        : base(location) => Condition = condition;

    /// <summary>Gets the condition.</summary>
    public Expression Condition { get; }

    /// <inheritdoc />
    /// <remarks>The clause occurs only where the grammar of XQuery 4.0 allows any order, so the rank of the fixed order of XQuery 1.0 never applies to it.</remarks>
    public override int Rank => BindingRank;

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Nodes => [Condition];

    /// <inheritdoc />
    public override FlworStage Lower(LoweringContext context, Func<FlworStage> lowerRest)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(lowerRest);

        return new WhileStage(context.Lower(Condition), lowerRest());
    }
}
