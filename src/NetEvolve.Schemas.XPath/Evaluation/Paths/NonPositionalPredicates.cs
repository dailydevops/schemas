namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Recognizes predicates that never select by position (XPath 2.0, 3.2.2), so that <c>descendant-or-self::node()/child::T[P]</c> may
/// become <c>descendant::T[P]</c>: the candidates are the same nodes, and <c>P</c> reads neither <c>position()</c> nor <c>last()</c>.
/// </summary>
/// <remarks>
/// A predicate selects by position when its value is a number, so only forms that cannot be numeric qualify: a comparison, a logical
/// expression, a call of a boolean function of the default function namespace, and a path of axis steps. Limitation: every other form,
/// such as a variable or a path that ends in a function call, keeps the expanded form.
/// </remarks>
internal static class NonPositionalPredicates
{
    private static readonly HashSet<string> BooleanFunctions =
    [
        "boolean",
        "contains",
        "empty",
        "ends-with",
        "exists",
        "false",
        "matches",
        "not",
        "starts-with",
        "true",
    ];

    /// <summary>Determines whether none of the predicates can select by position.</summary>
    /// <param name="predicates">The predicates of a step.</param>
    /// <param name="defaultFunctionNamespace">The default function namespace of the static context.</param>
    /// <param name="builtInNamespace">The namespace of the built-in functions.</param>
    /// <param name="maxDepth">The recursion depth limit; a predicate nested deeper is not provably non-positional, and the lowering then reports the depth.</param>
    /// <param name="statics">
    /// The static context, or <see langword="null"/> when a call of the default function namespace is the only kind that matters. With it, a call of
    /// a host function is not provably focus-free: its default values can read the focus of the caller (XSLT 4.0 draft, "Parameters").
    /// </param>
    /// <returns><see langword="true"/> when every predicate is provably non-positional.</returns>
    public static bool All(
        IReadOnlyList<Expression> predicates,
        string defaultFunctionNamespace,
        string builtInNamespace,
        int maxDepth,
        XPathStaticContext? statics = null
    )
    {
        if (!string.Equals(defaultFunctionNamespace, builtInNamespace, StringComparison.Ordinal))
        {
            return false;
        }

        for (var i = 0; i < predicates.Count; i++)
        {
            if (!IsNeverNumeric(predicates[i], 1, maxDepth, statics))
            {
                return false;
            }
        }

        return true;
    }

    // The value of the predicate is a boolean, a string, or nodes, and no position or size is read at the focus of the predicate.
    private static bool IsNeverNumeric(Expression expression, int depth, int maxDepth, XPathStaticContext? statics) =>
        depth <= maxDepth
        && expression switch
        {
            ComparisonExpression comparison => FocusFree(comparison.Left, depth + 1, maxDepth, statics)
                && FocusFree(comparison.Right, depth + 1, maxDepth, statics),
            LogicalExpression logical => FocusFree(logical.Left, depth + 1, maxDepth, statics)
                && FocusFree(logical.Right, depth + 1, maxDepth, statics),
            FunctionCall { Name.Prefix: null } call
                when BooleanFunctions.Contains(call.Name.LocalName) && !IsHostCall(call, statics) => AllFocusFree(
                call.Arguments,
                depth + 1,
                maxDepth,
                statics
            ),
            PathExpression path => AllAxisSteps(path),
            AxisStep => true,
            ParenthesizedExpression { Inner: { } inner } => IsNeverNumeric(inner, depth + 1, maxDepth, statics),
            _ => false,
        };

    // The expression reads neither position() nor last(); the predicates of a nested step have a focus of their own.
    private static bool FocusFree(Expression expression, int depth, int maxDepth, XPathStaticContext? statics) =>
        depth <= maxDepth
        && expression switch
        {
            StringLiteral or IntegerLiteral or DecimalLiteral or DoubleLiteral or ContextItemExpression => true,
            VariableReference or AxisStep => true,
            ComparisonExpression comparison => FocusFree(comparison.Left, depth + 1, maxDepth, statics)
                && FocusFree(comparison.Right, depth + 1, maxDepth, statics),
            LogicalExpression logical => FocusFree(logical.Left, depth + 1, maxDepth, statics)
                && FocusFree(logical.Right, depth + 1, maxDepth, statics),
            ArithmeticExpression arithmetic => FocusFree(arithmetic.Left, depth + 1, maxDepth, statics)
                && FocusFree(arithmetic.Right, depth + 1, maxDepth, statics),
            UnaryExpression unary => FocusFree(unary.Operand, depth + 1, maxDepth, statics),
            ParenthesizedExpression { Inner: null } => true,
            ParenthesizedExpression { Inner: { } inner } => FocusFree(inner, depth + 1, maxDepth, statics),
            FunctionCall call => call.Name.LocalName is not ("position" or "last")
                && !IsHostCall(call, statics)
                && AllFocusFree(call.Arguments, depth + 1, maxDepth, statics),
            PathExpression path => AllFocusFreeSteps(path, depth + 1, maxDepth, statics),
            _ => false,
        };

    // A call of a function that the host registered: a stylesheet function whose default values read the focus of the caller (position(),
    // last(), or the context item) takes it from the focus of the predicate, so the predicate is not provably free of the position.
    private static bool IsHostCall(FunctionCall call, XPathStaticContext? statics)
    {
        // Only XPath 4.0 lets a stylesheet function have a default value that reads the focus, or be in no namespace.
        if (statics is null || statics.Version != XPathVersion.V40)
        {
            return false;
        }

        if (call.Name.NamespaceUri is not null)
        {
            return !IsBuiltIn(call.Name.NamespaceUri);
        }

        if (call.Name.Prefix is not null)
        {
            return !statics.TryResolveNamespace(call.Name.Prefix, out var uri) || !IsBuiltIn(uri!);
        }

        return statics.UnprefixedFunctionNamespace(call.Name.LocalName, call.Arguments.Count).Length == 0;
    }

    private static bool IsBuiltIn(string namespaceName) =>
        string.Equals(namespaceName, XPathStaticContext.Default.DefaultFunctionNamespace, StringComparison.Ordinal)
        || string.Equals(namespaceName, "http://www.w3.org/2001/XMLSchema", StringComparison.Ordinal);

    private static bool AllFocusFree(
        IReadOnlyList<Expression> expressions,
        int depth,
        int maxDepth,
        XPathStaticContext? statics
    )
    {
        for (var i = 0; i < expressions.Count; i++)
        {
            if (!FocusFree(expressions[i], depth + 1, maxDepth, statics))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AllFocusFreeSteps(PathExpression path, int depth, int maxDepth, XPathStaticContext? statics)
    {
        for (var i = 0; i < path.Steps.Count; i++)
        {
            if (!FocusFree(path.Steps[i], depth + 1, maxDepth, statics))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AllAxisSteps(PathExpression path)
    {
        for (var i = 0; i < path.Steps.Count; i++)
        {
            if (path.Steps[i] is not AxisStep)
            {
                return false;
            }
        }

        return true;
    }
}
