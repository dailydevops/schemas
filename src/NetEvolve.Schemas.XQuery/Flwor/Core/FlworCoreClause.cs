namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// Base of the clauses that the FLWOR expression of this folder runs: it carries the position of the clause in the grammar, the nodes
/// below it, and the hook that lowers it, so a later clause (<c>order by</c>) is a class and a registration; it may still need a hook for the end of the stream, which a sort has and the stages here do not.
/// </summary>
internal abstract class FlworCoreClause : FlworClause
{
    /// <summary>Rank of the <see langword="for"/> and <see langword="let"/> clauses: any number of them start a FLWOR expression.</summary>
    public const int BindingRank = 0;

    /// <summary>Rank of the <see langword="where"/> clause: at most one, after every binding clause.</summary>
    public const int WhereRank = 1;

    /// <summary>Rank of the <c>order by</c> clause: at most one, after the <see langword="where"/> clause.</summary>
    public const int OrderRank = 2;

    /// <summary>Initializes a new instance of the <see cref="FlworCoreClause"/> class.</summary>
    /// <param name="location">The offset and length of the clause in the query text.</param>
    protected FlworCoreClause(SourceSpan location)
        : base(location) { }

    /// <summary>Gets the rank of the clause in the grammar; the clauses of a FLWOR expression come in ascending rank, and a rank above <see cref="BindingRank"/> occurs at most once.</summary>
    public abstract int Rank { get; }

    /// <summary>Gets the nodes below the clause in source order, for the visitors of the syntax tree.</summary>
    public abstract IReadOnlyList<SyntaxNode> Nodes { get; }

    /// <summary>Adds the clause to a list; a clause that stands for several bindings adds one clause for each, so every variable is one level of the lowering.</summary>
    /// <param name="into">The list.</param>
    public virtual void Flatten(List<FlworCoreClause> into) => into.Add(this);

    /// <summary>Gets the names of the variables the clause binds, in source order; a clause that ends a tuple stream (<c>order by</c>) keeps the values of the variables of the clauses before it.</summary>
    public virtual IReadOnlyList<QualifiedName> BoundVariables => [];

    /// <summary>Lowers the clause with the clauses before it at hand; the default ignores them.</summary>
    /// <param name="context">The lowering context.</param>
    /// <param name="lowerRest">Lowers the clauses after this one and the return expression; call it while the variables of the clause are in scope.</param>
    /// <param name="preceding">The clauses before this one in source order.</param>
    /// <returns>The stage.</returns>
    public virtual FlworStage Lower(
        LoweringContext context,
        Func<FlworStage> lowerRest,
        IReadOnlyList<FlworCoreClause> preceding
    ) => Lower(context, lowerRest);

    /// <summary>Lowers the clause: it lowers its own expressions, declares its variables for the lifetime of the lowering of the rest, and returns the stage that runs the clause and then the rest.</summary>
    /// <param name="context">The lowering context.</param>
    /// <param name="lowerRest">Lowers the clauses after this one and the return expression; call it while the variables of the clause are in scope.</param>
    /// <returns>The stage.</returns>
    public abstract FlworStage Lower(LoweringContext context, Func<FlworStage> lowerRest);
}
