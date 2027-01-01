namespace NetEvolve.Schemas.XPath.Functions.HigherOrder;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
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
        "but with",
    };

    private static readonly ConcurrentDictionary<string, CompiledExpression> Compiled = new(StringComparer.Ordinal);

    // The functions of the operators under a default collation other than the codepoint collation, by collation instance: the entries go with the
    // collation, so a host that registers its own collation under a URI never meets the function of another host.
    private static readonly ConditionalWeakTable<
        XPathCollation,
        ConcurrentDictionary<string, CompiledExpression>
    > CompiledByCollation = new();

    /// <summary>Gets the function item of an operator.</summary>
    /// <param name="operatorName">The operator, as the draft spells it.</param>
    /// <param name="context">The evaluation context that creates the item.</param>
    /// <param name="defaultCollation">The default collation of the static context of the call; the operators compare strings with it.</param>
    /// <returns>The function item, as a sequence of one item.</returns>
    /// <exception cref="XPathException">The operator is not supported (XPTY0004).</exception>
    public static XdmSequence Get(string operatorName, XPathEvaluationContext context, XPathCollation defaultCollation)
    {
        if (!Operators.Contains(operatorName))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var cache = ReferenceEquals(defaultCollation, CodepointCollation.Instance)
            ? Compiled
            : CompiledByCollation.GetValue(defaultCollation, static _ => new ConcurrentDictionary<
                string,
                CompiledExpression
            >(StringComparer.Ordinal));
        if (!cache.TryGetValue(operatorName, out var compiled))
        {
            compiled = cache.GetOrAdd(
                operatorName,
                Compile(operatorName, ReferenceEquals(cache, Compiled) ? null : defaultCollation)
            );
        }

        return compiled.Evaluate(context);
    }

    private static CompiledExpression Compile(string operatorName, XPathCollation? defaultCollation)
    {
        var text =
            operatorName == ","
                ? "function($x as item()*, $y as item()*) as item()* { $x, $y }"
                : $"function($x as item()*, $y as item()*) as item()* {{ $x {operatorName} $y }}";
        var builder = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V40);
        if (defaultCollation is not null)
        {
            _ = builder.WithCollation(defaultCollation).WithDefaultCollation(defaultCollation.Uri);
        }

        var statics = builder.Build();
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
