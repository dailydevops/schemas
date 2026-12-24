namespace NetEvolve.Schemas.XPath.Compilation.Optimization;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Evaluation.Paths;

/// <summary>
/// Turns a positional predicate at the front of a predicate list into a <see cref="PositionalCutoff"/> (XPath 2.0, 3.2.2): <c>[N]</c>,
/// <c>[position() op N]</c> over an integer literal, such comparisons joined by <see langword="and"/>, and <c>[last()]</c>. The cutoff keeps the positions it names without evaluating a predicate
/// per item, and a bounded one stops the walk of a step, or of the path that a filter expression reads.
/// </summary>
/// <remarks>
/// Only the first predicate qualifies, because the position of an item counts among the items the predicates before it kept. Limitation: a
/// literal beyond a billion, a decimal or double literal, and a comparison with <c>position()</c> on the right are left as predicates.
/// </remarks>
internal static class PositionalCutoffRewrite
{
    private const long Bound = 1_000_000_000;

    /// <summary>Recognizes a positional predicate.</summary>
    /// <param name="predicate">The lowered predicate.</param>
    /// <param name="cutoff">The cutoff when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the predicate selects by position over literals only.</returns>
    public static bool TryRecognize(ExecutableNode predicate, out PositionalCutoff cutoff)
    {
        cutoff = default;
        switch (predicate)
        {
            case ConstantNode constant when TryGetInteger(constant, out var number):
                cutoff = number < 1 ? PositionalCutoff.Range(1, 0) : PositionalCutoff.Range((int)number, (int)number);
                return true;
            case not null when BuiltInCall.Is(predicate, "last", 0):
                cutoff = PositionalCutoff.LastItem();
                return true;
            default:
                return TryRecognizeBoolean(predicate, out cutoff);
        }
    }

    // A comparison of position() with an integer literal, or such comparisons joined by and. Both operands of an and depend on the position
    // only and cannot raise an error, so their conjunction keeps the intersection of the ranges. A number or last() as an operand is an
    // effective boolean value, not a position, and does not qualify.
    private static bool TryRecognizeBoolean(ExecutableNode? predicate, out PositionalCutoff cutoff)
    {
        cutoff = default;
        switch (predicate)
        {
            case ValueComparisonNode { Right: ConstantNode bound } value
                when BuiltInCall.Is(value.Left, "position", 0) && TryGetInteger(bound, out var number):
                return TryRelate(value.Relation, number, out cutoff);
            case GeneralComparisonNode { Right: ConstantNode bound } general
                when BuiltInCall.Is(general.Left, "position", 0) && TryGetInteger(bound, out var number):
                return TryRelate(general.Relation, number, out cutoff);
            case LogicalNode { IsAnd: true } logical
                when TryRecognizeBoolean(logical.Left, out var left)
                    && TryRecognizeBoolean(logical.Right, out var right):
                cutoff = PositionalCutoff.Range(Math.Max(left.First, right.First), Math.Min(left.Last, right.Last));
                return true;
            default:
                return false;
        }
    }

    private static bool TryGetInteger(ConstantNode constant, out long number)
    {
        number = 0;
        return constant.Value.Count == 1
            && constant.Value[0].TryGetInteger(out number)
            && number is > -Bound and < Bound;
    }

    private static bool TryRelate(ComparisonRelation relation, long number, out PositionalCutoff cutoff)
    {
        var n = (int)number;
        switch (relation)
        {
            case ComparisonRelation.Equal:
                cutoff = n < 1 ? PositionalCutoff.Range(1, 0) : PositionalCutoff.Range(n, n);
                return true;
            case ComparisonRelation.LessThanOrEqual:
                cutoff = PositionalCutoff.Range(1, n);
                return true;
            case ComparisonRelation.LessThan:
                cutoff = PositionalCutoff.Range(1, n - 1);
                return true;
            case ComparisonRelation.GreaterThan:
                cutoff = PositionalCutoff.Range(n < 0 ? 1 : n + 1, int.MaxValue);
                return true;
            case ComparisonRelation.GreaterThanOrEqual:
                cutoff = PositionalCutoff.Range(n < 1 ? 1 : n, int.MaxValue);
                return true;
            default:
                cutoff = default;
                return false;
        }
    }

    /// <summary>Splits a positional predicate off the front of the predicates of a filter.</summary>
    /// <param name="filter">The lowered filter.</param>
    /// <returns>The filter itself, or the filter with the cutoff.</returns>
    public static FilterNode RewriteFilter(FilterNode filter)
    {
        var predicates = filter.PredicateArray;
        if (filter.Cutoff is not null || predicates.Length == 0 || !TryRecognize(predicates[0], out var cutoff))
        {
            return filter;
        }

        // A bounded cutoff counts positions of the primary expression in its own order, so a path that can stop early reads that many nodes.
        if (cutoff.Budget > 0 && filter.Primary is PathNode path)
        {
            _ = path.TryLimit(cutoff.Budget);
        }

        return new FilterNode(filter.Primary, Skip(predicates), cutoff);
    }

    /// <summary>Splits a positional predicate off the front of the predicates of each step of a path.</summary>
    /// <param name="path">The lowered path.</param>
    /// <returns>The path itself, or the path over the steps with the cutoff.</returns>
    public static PathNode RewritePath(PathNode path)
    {
        var original = path.StepArray;
        PathStep[]? steps = null;
        for (var i = 0; i < original.Length; i++)
        {
            if (original[i] is AxisPathStep { Cutoff: null } step)
            {
                var predicates = step.PredicateArray;
                if (predicates.Length > 0 && TryRecognize(predicates[0], out var cutoff))
                {
                    steps ??= Copy(original);
                    steps[i] = step.With(Skip(predicates), cutoff);
                }
            }
        }

        return steps is null ? path : path.WithSteps(steps);
    }

    private static PathStep[] Copy(PathStep[] steps)
    {
        var copy = new PathStep[steps.Length];
        for (var i = 0; i < copy.Length; i++)
        {
            copy[i] = steps[i];
        }

        return copy;
    }

    private static ExecutableNode[] Skip(ExecutableNode[] predicates)
    {
        var rest = new ExecutableNode[predicates.Length - 1];
        for (var i = 0; i < rest.Length; i++)
        {
            rest[i] = predicates[i + 1];
        }

        return rest;
    }
}
