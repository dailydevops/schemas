namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Decides whether an expression is navigational (XPath 4.0, "Path operator"): the context item, an axis step, an absolute path, and the
/// expressions that combine only navigational expressions. For a JNode as the origin, a step that is not navigational selects among the
/// children by key instead of navigating.
/// </summary>
internal static class Navigational
{
    /// <summary>Determines whether an expression is navigational.</summary>
    /// <param name="expression">The expression, as the right operand of a path operator.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public static bool Is(Expression expression) =>
        expression switch
        {
            ContextItemExpression or AxisStep => true,
            PathExpression path => path.Root != PathRoot.Relative || AllAre(path.Steps),
            SetExpression set => Is(set.Left) && Is(set.Right),
            FilterExpression filter => Is(filter.Primary),
            SequenceExpression sequence => AllAre(sequence.Items),
            ParenthesizedExpression parenthesized => parenthesized.Inner is null || Is(parenthesized.Inner),
            IfExpression conditional => Is(conditional.Then) && Is(conditional.Else),
            LetExpression let => Is(let.Return),
            ForExpression loop => Is(loop.Return),
            OtherwiseExpression otherwise => Is(otherwise.Left) && Is(otherwise.Right),
            IResultOperands composite => AllAre(composite.ResultOperands),
            _ => false,
        };

    private static bool AllAre(System.Collections.Generic.IReadOnlyList<Expression> expressions)
    {
        for (var i = 0; i < expressions.Count; i++)
        {
            if (!Is(expressions[i]))
            {
                return false;
            }
        }

        return true;
    }
}
