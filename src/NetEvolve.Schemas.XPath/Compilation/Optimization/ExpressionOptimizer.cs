namespace NetEvolve.Schemas.XPath.Compilation.Optimization;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compatibility;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Evaluation.Paths;

/// <summary>
/// The optimization stage (XPath 2.0, 2.3.4): rewrites a lowered node into an equivalent one. The lowering calls it for each node after the
/// operands were lowered, so a rewrite sees operands that are rewritten already. Every rewrite keeps the result and the dynamic errors that
/// the specification does not allow an implementation to skip.
/// </summary>
internal static class ExpressionOptimizer
{
    /// <summary>Applies the enabled rewrites to a node that was just lowered, its operands being rewritten already.</summary>
    /// <param name="node">The node.</param>
    /// <param name="optimizations">The rewrites that are enabled.</param>
    /// <param name="version">The language version of the expression; a fold evaluates by its rules.</param>
    /// <returns>The node itself, or the node that replaces it.</returns>
    /// <remarks>
    /// The rewrites run in a fixed order: constant folding, the positional cutoff (of a path: while its steps are lowered), the early exits of existence, of boolean tests, and of count
    /// comparisons. A node of a kind that only some of them look at is dispatched once to those, in that order, so a node that none of them
    /// looks at (a constant, a variable, a function call with no early exit) is not offered to each in turn.
    /// </remarks>
    public static ExecutableNode Rewrite(ExecutableNode node, XPathOptimizations optimizations, XPathVersion version)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (optimizations == XPathOptimizations.None)
        {
            return node;
        }

        var rewritten =
            (optimizations & XPathOptimizations.ConstantFolding) != 0 ? ConstantFolding.Rewrite(node, version) : node;
        switch (rewritten)
        {
            case PathNode path:
                // The positional cutoff of a step was decided when the step was lowered, before the path existed.
                if ((optimizations & XPathOptimizations.BooleanExit) != 0)
                {
                    EarlyExitRewrites.BooleanPath(path);
                }

                return path;
            case FilterNode filter:
                if ((optimizations & XPathOptimizations.PositionalCutoff) != 0)
                {
                    filter = PositionalCutoffRewrite.RewriteFilter(filter);
                }

                if ((optimizations & XPathOptimizations.BooleanExit) != 0)
                {
                    EarlyExitRewrites.LimitAll(filter.PredicateArray);
                }

                return filter;
            case CallNode call:
                if ((optimizations & XPathOptimizations.ExistenceExit) != 0)
                {
                    EarlyExitRewrites.Existence(call);
                }

                return call;
            case IfNode or LogicalNode:
                if ((optimizations & XPathOptimizations.BooleanExit) != 0)
                {
                    _ = EarlyExitRewrites.Boolean(rewritten);
                }

                return rewritten;
            case ValueComparisonNode or GeneralComparisonNode or CompatibilityGeneralComparisonNode:
                if ((optimizations & XPathOptimizations.CountComparisonExit) != 0)
                {
                    _ = EarlyExitRewrites.CountComparison(rewritten);
                }

                return rewritten;
            default:
                return rewritten;
        }
    }
}
