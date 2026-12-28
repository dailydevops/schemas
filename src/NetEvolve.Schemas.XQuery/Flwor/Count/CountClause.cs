namespace NetEvolve.Schemas.XQuery.Flwor.Count;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>A <c>count</c> clause (XQuery 3.0, section 3.12.5): <c>count $v</c> binds the one-based position of the tuple in the stream.</summary>
internal sealed class CountClause : FlworCoreClause
{
    /// <summary>Initializes a new instance of the <see cref="CountClause"/> class.</summary>
    /// <param name="location">The offset and length of the clause in the query text.</param>
    /// <param name="name">The name of the variable.</param>
    public CountClause(SourceSpan location, QualifiedName name)
        : base(location) => Name = name;

    /// <summary>Gets the name of the variable.</summary>
    public QualifiedName Name { get; }

    /// <inheritdoc />
    /// <remarks>The clause occurs only where the grammar of XQuery 3.0 allows any order, so the rank of the fixed order of XQuery 1.0 never applies to it.</remarks>
    public override int Rank => BindingRank;

    /// <inheritdoc />
    public override IReadOnlyList<QualifiedName> BoundVariables => [Name];

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Nodes => [];

    /// <inheritdoc />
    public override FlworStage Lower(LoweringContext context, Func<FlworStage> lowerRest)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(lowerRest);

        using var scope = context.DeclareVariable(Name);
        return new CountStage(context.ResolveVariable(Name), lowerRest(), Location);
    }
}
