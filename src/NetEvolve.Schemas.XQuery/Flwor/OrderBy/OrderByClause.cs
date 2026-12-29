namespace NetEvolve.Schemas.XQuery.Flwor.OrderBy;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Construction.Direct;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>An <c>order by</c> clause (XQuery 1.0, section 3.8.3): <c>(stable)? order by spec, ...</c>; it sorts the tuples of the stream before it.</summary>
internal sealed class OrderByClause : FlworCoreClause
{
    // XQST0076: a collation of an order spec is not supported.
    private const string UnsupportedCollationCode = "XQST0076";

    /// <summary>Initializes a new instance of the <see cref="OrderByClause"/> class.</summary>
    /// <param name="location">The offset and length of the clause in the query text.</param>
    /// <param name="stable">Whether the clause starts with <see langword="stable"/>.</param>
    /// <param name="specs">The order specs in source order, at least one.</param>
    public OrderByClause(SourceSpan location, bool stable, IReadOnlyList<OrderSpec> specs)
        : base(location)
    {
        Stable = stable;
        Specs = specs;
    }

    /// <summary>Gets a value indicating whether the clause starts with <see langword="stable"/>. The sort is stable either way, which a plain <c>order by</c> may be.</summary>
    public bool Stable { get; }

    /// <summary>Gets the order specs in source order.</summary>
    public IReadOnlyList<OrderSpec> Specs { get; }

    /// <inheritdoc />
    public override int Rank => OrderRank;

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Nodes
    {
        get
        {
            var keys = new List<SyntaxNode>(Specs.Count);
            foreach (var spec in Specs)
            {
                keys.Add(spec.Key);
            }

            return keys;
        }
    }

    /// <inheritdoc />
    public override FlworStage Lower(LoweringContext context, Func<FlworStage> lowerRest) =>
        Lower(context, lowerRest, []);

    /// <inheritdoc />
    public override FlworStage Lower(
        LoweringContext context,
        Func<FlworStage> lowerRest,
        IReadOnlyList<FlworCoreClause> preceding
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(lowerRest);
        ArgumentNullException.ThrowIfNull(preceding);

        // The tuple is the variables of the clauses before this one; a name bound twice is one variable, the innermost.
        var variables = new List<XPathQName>();
        foreach (var clause in preceding)
        {
            foreach (var name in clause.BoundVariables)
            {
                var resolved = context.ResolveVariable(name);
                if (!variables.Contains(resolved))
                {
                    variables.Add(resolved);
                }
            }
        }

        var specs = new OrderByStage.Spec[Specs.Count];
        for (var i = 0; i < specs.Length; i++)
        {
            var spec = Specs[i];
            specs[i] = new OrderByStage.Spec(
                context.Lower(spec.Key),
                spec.Descending,
                spec.EmptyGreatest ?? DirectConstructorSettings.GetEmptyGreatest(context.StaticContext),
                ResolveCollation(context, spec)
            );
        }

        return new OrderByStage([.. variables], specs, lowerRest(), Location);
    }

    // The collation of the spec; the default collation of the static context when the spec names none.
    private static XPathCollation ResolveCollation(LoweringContext context, OrderSpec spec)
    {
        var staticContext = context.StaticContext;
        if (spec.Collation is null)
        {
            return staticContext.DefaultCollation;
        }

        return staticContext.Collations.TryResolve(spec.Collation, staticContext.StaticBase, out var collation)
            ? collation!
            : throw XQueryErrors.CreateException(
                UnsupportedCollationCode,
                "The collation of an order spec is not supported.",
                spec.Location.Offset,
                spec.Location.Length
            );
    }
}
