namespace NetEvolve.Schemas.XPath.Evaluation.Flow30;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Recognizes an expression that depends on the focus and on nothing else, so that its evaluation can be deferred until a consumer reads the result
/// (#3390): the simple map operator evaluates such a right side item by item while the result is read, because no variable, function item, or size
/// of the left side can have changed by then.
/// </summary>
/// <remarks>
/// A whitelist: literals, the context item, arithmetic, comparisons, logic, conditionals, sequences, the lookup operators, and calls of functions of the
/// default function namespace other than <c>last</c>. Everything else (a variable, a path, an inline function, a constructor) is not closed, and the
/// operator then reads its left side at once, as before. Limitation: an expression with a nested map or a predicate is not closed, although it might be.
/// </remarks>
internal static class ClosedExpressions
{
    /// <summary>Determines whether the expression reads the focus only.</summary>
    /// <param name="expression">The expression.</param>
    /// <param name="statics">The static context.</param>
    /// <param name="maxDepth">The recursion depth limit; a deeper expression is not closed, and the lowering reports the depth.</param>
    /// <returns><see langword="true"/> when the expression is closed.</returns>
    public static bool IsClosed(Expression expression, XPathStaticContext statics, int maxDepth)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(statics);

        return string.Equals(
                statics.DefaultFunctionNamespace,
                XPathStaticContext.Default.DefaultFunctionNamespace,
                StringComparison.Ordinal
            ) && IsClosed(expression, 1, maxDepth);
    }

    private static bool IsClosed(Expression? expression, int depth, int maxDepth) =>
        depth <= maxDepth
        && expression switch
        {
            null => true,
            ContextItemExpression or IntegerLiteral or DecimalLiteral or DoubleLiteral or StringLiteral => true,
            ParenthesizedExpression parenthesized => IsClosed(parenthesized.Inner, depth + 1, maxDepth),
            SequenceExpression sequence => AllClosed(sequence.Items, depth + 1, maxDepth),
            ArithmeticExpression arithmetic => IsClosed(arithmetic.Left, depth + 1, maxDepth)
                && IsClosed(arithmetic.Right, depth + 1, maxDepth),
            ComparisonExpression comparison => IsClosed(comparison.Left, depth + 1, maxDepth)
                && IsClosed(comparison.Right, depth + 1, maxDepth),
            LogicalExpression logical => IsClosed(logical.Left, depth + 1, maxDepth)
                && IsClosed(logical.Right, depth + 1, maxDepth),
            UnaryExpression unary => IsClosed(unary.Operand, depth + 1, maxDepth),
            IfExpression conditional => IsClosed(conditional.Condition, depth + 1, maxDepth)
                && IsClosed(conditional.Then, depth + 1, maxDepth)
                && IsClosed(conditional.Else, depth + 1, maxDepth),
            LookupExpression lookup => IsClosed(lookup.Operand, depth + 1, maxDepth)
                && IsClosed(lookup.Key, depth + 1, maxDepth),
            FunctionCall { Name.Prefix: null } call => !string.Equals(
                call.Name.LocalName,
                "last",
                StringComparison.Ordinal
            ) && AllClosed(call.Arguments, depth + 1, maxDepth),
            _ => false,
        };

    private static bool AllClosed(IReadOnlyList<Expression> expressions, int depth, int maxDepth)
    {
        for (var i = 0; i < expressions.Count; i++)
        {
            if (!IsClosed(expressions[i], depth, maxDepth))
            {
                return false;
            }
        }

        return true;
    }
}
