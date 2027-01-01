namespace NetEvolve.Schemas.XQuery.Flwor.GroupBy;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// The binding of a grouping spec with an expression (XQuery 3.0, section 3.10.7): <c>group by $g := expr</c> is a <see langword="let"/> clause for <c>$g</c> before the <c>group by</c>
/// clause, so the expression sees the variables before it, the grouping variables of the earlier specs included. The value is the atomized key.
/// </summary>
internal sealed class GroupKeyClause : FlworCoreClause
{
    private readonly GroupingSpec _spec;

    /// <summary>Initializes a new instance of the <see cref="GroupKeyClause"/> class.</summary>
    /// <param name="spec">The grouping spec with an expression.</param>
    public GroupKeyClause(GroupingSpec spec)
        : base(spec.Location) => _spec = spec;

    /// <inheritdoc />
    public override int Rank => BindingRank;

    /// <inheritdoc />
    public override IReadOnlyList<QualifiedName> BoundVariables => [_spec.Name];

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Nodes => [_spec.Key];

    /// <inheritdoc />
    public override FlworStage Lower(LoweringContext context, Func<FlworStage> lowerRest)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(lowerRest);

        var source = context.Lower(_spec.Key);
        var type = _spec.Type is null ? null : SequenceTypeMatcher.Create(_spec.Type, context.StaticContext);

        // XQuery 4.0 converts the key to the declared type by the coercion rules, which relabel an integer as xs:long, for example.
        var coercion =
            _spec.Type is not null && context.StaticContext.Version >= XPathVersion.V40
                ? CoercionPlan.Create(_spec.Type, context.StaticContext)
                : null;
        using var scope = context.DeclareVariable(_spec.Name);
        return new GroupKeyStage(context.ResolveVariable(_spec.Name), type, source, lowerRest(), Location, coercion);
    }
}
