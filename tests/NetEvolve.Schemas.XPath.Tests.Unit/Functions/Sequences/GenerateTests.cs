namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary><c>fn:generate</c> of Functions and Operators 4.0 (qt4cg/qtspecs commit f0c99407), visible in XPath 4.0 only.</summary>
public class GenerateTests
{
    [Test]
    public async Task Registry_ResolvesArityTwo_InXPath40Only(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var arity = 0; arity <= 3; arity++)
        {
            await Assert.That(Delta3Harness.TryResolve("generate", arity, out _, XPathVersion.V31)).IsFalse();
            await Assert
                .That(Delta3Harness.TryResolve("generate", arity, out _, XPathVersion.V40))
                .IsEqualTo(arity == 2);
        }
    }

    [Test]
    [Arguments("string-join(subsequence(generate(3, fn { . + 1 }), 1, 4) ! string(), ',')", "string:3,4,5,6")]
    [Arguments("string-join(generate(1, fn($i, $p) { $i * 2 [$p lt 4] }) ! string(), ',')", "string:1,2,4,8")]
    [Arguments("generate(1, fn() { () })", "integer:1")]
    [Arguments("head(generate(1, fn { . + 1 }))", "integer:1")]
    [Arguments("exists(generate(1, fn { . + 1 }))", "boolean:True")]
    [Arguments("count(generate(5, fn { (. - 1)[. gt 0] }))", "integer:5")]
    public async Task Generate_ProducesTheStatesInOrder(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("generate(0, fn { . + 2 })[20]", "integer:38")]
    [Arguments("generate(1, fn() { 12 })[100]", "integer:12")]
    public async Task Generate_WithAPositionalPredicate_ReadsOnlyThatFar(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V40).Build();
        _ = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out _);
        _ = ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out _,
            optimizations: XPathOptimizations.All
        );
        using var context = new XPathEvaluationContext();

        await Assert.That(ArithmeticFixture.Describe(compiled!.Evaluate(context))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("generate((), fn { . })")]
    [Arguments("generate((1, 2), fn { . })")]
    [Arguments("generate(1, 2)")]
    [Arguments("generate(1, fn($a, $b, $c) { $a })")]
    [Arguments("count(generate(1, fn { 1, 2 }))")]
    public async Task Generate_WhenAnArgumentOrAStateIsWrong_RaisesXpty0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Generate_ReadWithoutAnEnd_StopsAtTheWorkBudget(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = MapFixture.TryCompile("count(generate(1, fn { . }))", out _, XPathVersion.V40)!;
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(1000) };

        var exception = Assert.Throws<XPathException>(() => _ = compiled.Evaluate(context));

        await Assert.That(exception.Diagnostic.Code).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded.ToString());
    }

    [Test]
    public async Task Generate_ReadWithoutAnEnd_StopsAtTheSequenceSizeLimit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = MapFixture.TryCompile("count(generate(1, fn { . }))", out _, XPathVersion.V40)!;
        using var context = new XPathEvaluationContext();
        context.Limits = XPathLimits.Default.WithMaxSequenceSize(100);

        var exception = Assert.Throws<XPathException>(() => _ = compiled.Evaluate(context));

        await Assert.That(exception.Diagnostic.Code).IsEqualTo(XPathLimitErrors.SequenceSizeExceeded.ToString());
    }
}
