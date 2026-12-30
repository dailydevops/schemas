namespace NetEvolve.Schemas.XQuery.Flwor.Trace;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>A <c>trace</c> clause (XQuery 4.0, "Trace Clause"): the value of the expression goes to the trace hook of the host for each tuple, and the tuple stream is unchanged.</summary>
internal sealed class TraceClause : FlworCoreClause
{
    /// <summary>Initializes a new instance of the <see cref="TraceClause"/> class.</summary>
    /// <param name="location">The offset and length of the clause in the query text.</param>
    /// <param name="value">The expression whose value is traced.</param>
    public TraceClause(SourceSpan location, Expression value)
        : base(location) => Value = value;

    /// <summary>Gets the expression whose value is traced.</summary>
    public Expression Value { get; }

    /// <inheritdoc />
    /// <remarks>The clause occurs only where the grammar of XQuery 4.0 allows any order, so the rank of the fixed order of XQuery 1.0 never applies to it.</remarks>
    public override int Rank => BindingRank;

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Nodes => [Value];

    /// <inheritdoc />
    public override FlworStage Lower(LoweringContext context, Func<FlworStage> lowerRest)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(lowerRest);

        return new TraceStage(context.Lower(Value), lowerRest());
    }
}
