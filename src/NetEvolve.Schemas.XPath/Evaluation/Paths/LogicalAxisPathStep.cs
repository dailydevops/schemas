namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using System;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// An axis step whose only predicate combines comparisons and tests for a node by <see langword="and"/>, <see langword="or"/>, and
/// <see langword="not"/> and is decided by a <see cref="LogicalNodePredicate"/> (#999).
/// </summary>
internal sealed class LogicalAxisPathStep : AxisPathStep
{
    private readonly LogicalNodePredicate _compiled;

    /// <summary>Initializes a new instance of the <see cref="LogicalAxisPathStep"/> class.</summary>
    /// <param name="axis">The axis.</param>
    /// <param name="test">The node test.</param>
    /// <param name="predicates">The only predicate, in its general form for the evaluations the compiled form declines.</param>
    /// <param name="compiled">The compiled form of the predicate.</param>
    public LogicalAxisPathStep(
        Axis axis,
        XPathNodeTest test,
        ExecutableNode[] predicates,
        LogicalNodePredicate compiled
    )
        : base(axis, test, null, predicates) => _compiled = compiled;

    /// <inheritdoc />
    public override CompiledNodePredicate? Compiled => _compiled;

    /// <inheritdoc />
    public override bool Admits(
        XPathEvaluationContext context,
        in XPathNode candidate,
        ReadOnlySpan<XPathNodeMatcher> matchers
    )
    {
        context.Charge(1);
        if (_compiled.TryAdmits(context, candidate, matchers, out var holds))
        {
            return holds;
        }

        // The work of the predicate is charged; the focus is entered for the general form.
        _ = context.EnterFocus(XdmItem.FromNode(candidate), 1, 1);
        return Predicates[0].EvaluateBoolean(context);
    }
}
