namespace NetEvolve.Schemas.XPath.Functions.HigherOrder;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The function items that <c>fn:op</c> returns (Functions and Operators 4.0): the function of the XPath expression
/// <c>fn($x, $y) { $x ⊙ $y }</c> for an operator ⊙. Each function is compiled once from that expression under XPath 4.0, so the operator has
/// exactly the semantics of the expression, including the operand conversions and the errors.
/// </summary>
/// <remarks>Limitation: <c>but with</c> is not supported, because the engine has no record update expression; it is XPTY0004 like any other unknown operator.</remarks>
internal static class OperatorFunctions
{
    private static readonly HashSet<string> Operators = new(StringComparer.Ordinal)
    {
        ",",
        "and",
        "or",
        "+",
        "-",
        "*",
        "div",
        "idiv",
        "mod",
        "=",
        "<",
        "<=",
        ">",
        ">=",
        "!=",
        "eq",
        "lt",
        "le",
        "gt",
        "ge",
        "ne",
        "<<",
        ">>",
        "precedes",
        "follows",
        "precedes-or-is",
        "follows-or-is",
        "is",
        "is-not",
        "||",
        "|",
        "union",
        "except",
        "intersect",
        "to",
        "otherwise",
    };

    private static readonly ConcurrentDictionary<string, CompiledExpression> Compiled = new(StringComparer.Ordinal);

    /// <summary>Gets the function item of an operator.</summary>
    /// <param name="operatorName">The operator, as the draft spells it.</param>
    /// <param name="context">The evaluation context that creates the item.</param>
    /// <returns>The function item, as a sequence of one item.</returns>
    /// <exception cref="XPathException">The operator is not supported (XPTY0004).</exception>
    public static XdmSequence Get(string operatorName, XPathEvaluationContext context)
    {
        if (!Operators.Contains(operatorName))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var compiled = Compiled.GetOrAdd(operatorName, Compile);
        return compiled.Evaluate(context);
    }

    private static CompiledExpression Compile(string operatorName)
    {
        var text =
            operatorName == ","
                ? "function($x as item()*, $y as item()*) as item()* { $x, $y }"
                : $"function($x as item()*, $y as item()*) as item()* {{ $x {operatorName} $y }}";
        var statics = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V40).Build();
        if (
            !XPathParser.TryParse(text.AsSpan(), XPathVersion.V40, out var syntax, out var diagnostic)
            || !ExpressionCompiler.TryCompile(
                syntax!,
                text,
                statics,
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out var compiled,
                out diagnostic
            )
        )
        {
            throw new InvalidOperationException(
                $"The operator function of '{operatorName}' does not compile: {diagnostic.Code}"
            );
        }

        return compiled!;
    }
}
