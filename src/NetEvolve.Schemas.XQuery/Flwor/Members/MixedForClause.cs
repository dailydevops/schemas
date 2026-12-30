namespace NetEvolve.Schemas.XQuery.Flwor.Members;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>A <see langword="for"/> clause of XQuery 4.0 as parsed: its bindings, item bindings and structured ones in source order, each of which becomes a clause of its own.</summary>
internal sealed class MixedForClause : FlworCoreClause
{
    private readonly IReadOnlyList<FlworCoreClause> _clauses;

    /// <summary>Initializes a new instance of the <see cref="MixedForClause"/> class.</summary>
    /// <param name="location">The offset and length of the clause in the query text.</param>
    /// <param name="clauses">The clause of each binding in source order, at least one.</param>
    public MixedForClause(SourceSpan location, IReadOnlyList<FlworCoreClause> clauses)
        : base(location) => _clauses = clauses;

    /// <inheritdoc />
    public override int Rank => BindingRank;

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Nodes
    {
        get
        {
            List<SyntaxNode> nodes = [];
            foreach (var clause in _clauses)
            {
                nodes.AddRange(clause.Nodes);
            }

            return nodes;
        }
    }

    /// <inheritdoc />
    public override void Flatten(List<FlworCoreClause> into)
    {
        foreach (var clause in _clauses)
        {
            clause.Flatten(into);
        }
    }

    /// <inheritdoc />
    public override FlworStage Lower(LoweringContext context, Func<FlworStage> lowerRest) =>
        throw new InvalidOperationException("The clause is split into its bindings before it is lowered.");
}
