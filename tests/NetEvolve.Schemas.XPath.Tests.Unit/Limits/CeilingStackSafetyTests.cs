namespace NetEvolve.Schemas.XPath.Tests.Unit.Limits;

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Every accepted value of the recursion depth is safe on a small stack (#1855): input at the ceiling ends in a result or a coded
/// diagnostic, never in a stack overflow. The work runs on a thread with a 1 MB stack, the default of Windows.
/// </summary>
public class CeilingStackSafetyTests
{
    private const int OneMegabyte = 1024 * 1024;

    private static XPathStaticContext AtTheCeiling() =>
        XPathStaticContext.Default.ToBuilder().WithMaxRecursionDepth(XPathLimits.MaxRecursionDepthCeiling).Build();

    private static T OnSmallStack<T>(Func<T> work) => OnStack(OneMegabyte, work);

    private static T OnStack<T>(int size, Func<T> work)
    {
        T result = default!;
        Exception? failure = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    result = work();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            },
            size
        );
        thread.Start();
        thread.Join();
        return failure is null ? result : throw new InvalidOperationException("The work failed.", failure);
    }

    private static string Repeat(string unit, int count) => string.Concat(System.Linq.Enumerable.Repeat(unit, count));

    // One nesting level per repetition, up to the ceiling; the shapes cover the nodes that recurse most on the way to the result: nested parentheses (parser),
    // operators, function calls, flow expressions, quantifiers, predicates and conditionals.
    private static string Shape(string name, int levels) =>
        name switch
        {
            "parens" => new string('(', levels) + "1" + new string(')', levels),
            "chain" => "1" + Repeat("+1", levels),
            "functions" => Repeat("abs(", levels) + "1" + new string(')', levels),
            "flwor" => Repeat("for $x in 1 return ", levels) + "1",
            "quantified" => Repeat("some $x in 1 satisfies ", levels) + "true()",
            "predicates" => Repeat("(1)[.=", levels / 2) + "1" + new string(']', levels / 2), // a predicate and its comparison are two levels
            "conditionals" => Repeat("if (1) then ", levels) + "1" + Repeat(" else 2", levels),
            _ => new string('-', levels) + "1",
        };

    // Whatever the ceiling admits compiles and evaluates on a 1 MB stack: the ceiling is reachable, not just survivable (#1855).
    [Test]
    [Arguments("parens")]
    [Arguments("chain")]
    [Arguments("functions")]
    [Arguments("flwor")]
    [Arguments("quantified")]
    [Arguments("predicates")]
    [Arguments("conditionals")]
    [Arguments("unary")]
    public async Task Evaluate_NestingBelowTheCeiling_SucceedsOnASmallStack(string shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var xpath = Shape(shape, XPathLimits.MaxRecursionDepthCeiling - 4);
        var statics = AtTheCeiling();

        var status = OnSmallStack(() =>
        {
            var compiled = XPathExpression.TryCompile(xpath, statics);
            if (!compiled.Success)
            {
                return "compile:" + compiled.Diagnostic.Code;
            }

            using var context = new XPathEvaluationContext
            {
                Limits = XPathLimits.Default.WithMaxRecursionDepth(XPathLimits.MaxRecursionDepthCeiling),
            };
            var result = compiled.Expression!.TryEvaluate(context);
            return result.Status == XPathEvaluationStatus.Ok ? "ok" : "evaluate:" + result.Diagnostic.Code;
        });

        await Assert.That(status).IsEqualTo("ok");
    }

    // Defense in depth: a bound the stack cannot carry (the builder no longer accepts one) still ends in a diagnostic.
    [Test]
    [Arguments(9_000)]
    [Arguments(ValidationLimits.MaxDepthCeiling - 1)]
    public async Task Parse_NestedParenthesesUnderAnOversizedBound_EndsInADiagnostic_NotAStackOverflow(int depth)
    {
        var xpath = new string('(', depth) + "1" + new string(')', depth);

        var parsed = OnSmallStack(() =>
            XPathParser.TryParse(
                xpath.AsSpan(),
                XPathVersion.V20,
                ValidationLimits.MaxDepthCeiling,
                out _,
                out var diagnostic
            )
            || diagnostic.Code.Length > 0
        );

        await Assert.That(parsed).IsTrue();
    }

    // The depth is within the bound but the stack is spent: the check ends in the depth diagnostic, not a stack overflow.
    [Test]
    public async Task ThrowIfTooDeep_WithinTheBoundButOutOfStack_ThrowsTheDepthDiagnostic()
    {
        var code = OnSmallStack(() => ThrowWhenStackIsSpent(XPathLimits.Default));

        await Assert.That(code).IsEqualTo(XPathLimitErrors.RecursionDepthExceeded);
    }

    // The probe is for trees that can spend the stack: a tree of StackProbeDepth levels or fewer evaluates on a spent stack, a deeper one ends
    // in the depth diagnostic.
    [Test]
    [Arguments(1, "ok")]
    [Arguments(XPathLimits.StackProbeDepth - 3, "ok")]
    [Arguments(XPathLimits.StackProbeDepth + 2, "depth")]
    public async Task Evaluate_OnASpentStack_ProbesOnlyTreesAboveTheProbeDepth(int levels, string expected)
    {
        var xpath = Shape("chain", levels);

        var status = OnSmallStack(() => EvaluateWhenStackIsSpent(XPathExpression.Compile(xpath)));

        await Assert.That(status).IsEqualTo(expected);
    }

    private static string EvaluateWhenStackIsSpent(XPathExpression expression)
    {
        if (RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            return EvaluateWhenStackIsSpent(expression);
        }

        using var context = new XPathEvaluationContext();
        var result = expression.TryEvaluate(context);
        return result.Status == XPathEvaluationStatus.Ok ? "ok"
            : result.Diagnostic.QName == XPathLimitErrors.RecursionDepthExceeded ? "depth"
            : result.Diagnostic.Code;
    }

    private static XPathErrorCode? ThrowWhenStackIsSpent(XPathLimits limits)
    {
        if (RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            return ThrowWhenStackIsSpent(limits);
        }

        try
        {
            limits.ThrowIfTooDeep(1, default);
            return null;
        }
        catch (XPathException ex)
        {
            return ex.Diagnostic.QName;
        }
    }
}
