namespace NetEvolve.Schemas.XPath.Compilation.Optimization;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Compatibility;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Evaluates an operator over literals once, while the expression is compiled (XPath 2.0, 2.3.4). A fold that raises a dynamic error is
/// not made: the operator stays in the tree and raises the error where the specification places it, when it is evaluated, and not at all
/// when a branch that holds it is never evaluated.
/// </summary>
/// <remarks>
/// Limitation: only arithmetic, numeric comparisons, <see langword="and"/>, <see langword="or"/>, a conditional, <c>cast as</c>, <c>castable as</c>, and constructor functions over literals are folded. A comparison of strings is left to
/// the evaluation because the default collation is a dynamic setting; any other function call is never folded.
/// </remarks>
internal static class ConstantFolding
{
    /// <summary>Folds a node whose operands are literals.</summary>
    /// <param name="node">The lowered node.</param>
    /// <param name="version">The language version of the expression: the fold numbers the years of a date by it.</param>
    /// <returns>A constant, the taken branch of a conditional, or the node itself.</returns>
    public static ExecutableNode Rewrite(ExecutableNode node, XPathVersion version) =>
        node switch
        {
            ArithmeticNode { Left: ConstantNode, Right: ConstantNode } => Fold(node, version),
            UnaryArithmeticNode { Operand: ConstantNode } => Fold(node, version),
            CompatibilityArithmeticNode { Left: ConstantNode left, Right: ConstantNode right }
                when IsNumber(left, right) => Fold(node, version),
            CompatibilityUnaryNode { Operand: ConstantNode operand } when IsNumber(operand.Value) => Fold(
                node,
                version
            ),
            CompatibilityGeneralComparisonNode { Left: ConstantNode left, Right: ConstantNode right }
                when IsNumber(left, right) => Fold(node, version),
            ValueComparisonNode { Left: ConstantNode left, Right: ConstantNode right } when IsNumber(left, right) =>
                Fold(node, version),
            GeneralComparisonNode { Left: ConstantNode left, Right: ConstantNode right } when IsNumber(left, right) =>
                Fold(node, version),
            CastNode { Operand: ConstantNode } => Fold(node, version),
            CastableNode { Operand: ConstantNode } => Fold(node, version),
            CallNode { Function: ConstructorFunction } call when IsConstant(call) => Fold(node, version),
            LogicalNode { Left: ConstantNode, Right: ConstantNode } => Fold(node, version),
            IfNode { Condition: ConstantNode condition } conditional => Branch(conditional, condition),
            _ => node,
        };

    private static bool IsConstant(CallNode call)
    {
        for (var i = 0; i < call.Arguments.Count; i++)
        {
            if (call.Arguments[i] is not ConstantNode)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsNumber(ConstantNode left, ConstantNode right) =>
        IsNumber(left.Value) && IsNumber(right.Value);

    private static bool IsNumber(in XdmSequence value) =>
        value.Count == 1
        && (
            value[0].TryGetInteger(out _)
            || value[0].TryGetDecimal(out _)
            || value[0].TryGetDouble(out _)
            || value[0].TryGetFloat(out _)
        );

    private static ExecutableNode Fold(ExecutableNode node, XPathVersion version)
    {
        using var context = new XPathEvaluationContext();
        var outer = YearNumbering.Enter(version == XPathVersion.V40);
        try
        {
            return new ConstantNode(node.Evaluate(context));
        }
        catch (XPathException)
        {
            return node;
        }
        finally
        {
            YearNumbering.Leave(outer);
        }
    }

    // A folded constant (a date, say) may have no effective boolean value: the fold is not made, and the conditional raises where it is evaluated.
    private static ExecutableNode Branch(IfNode node, ConstantNode condition)
    {
        try
        {
            return XPathAtomization.EffectiveBooleanValue(condition.Value) ? node.Then : node.Else;
        }
        catch (XPathException)
        {
            return node;
        }
    }
}
