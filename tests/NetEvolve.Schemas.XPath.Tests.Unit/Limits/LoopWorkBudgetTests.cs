namespace NetEvolve.Schemas.XPath.Tests.Unit.Limits;

using System;
using System.Threading;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Unit.Compatibility;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Flow30;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

/// <summary>The predicate, general comparison, and simple map loops charge the work budget and observe the token (#1851).</summary>
public class LoopWorkBudgetTests
{
    [Test]
    [Arguments("(1 to 100000) ! (. + 1)")]
    [Arguments("(1 to 100000)[. = 0]")]
    [Arguments("(1 to 100000)[false()]")]
    [Arguments("(1 to 100000)[. = 0.5]")]
    public async Task Loop_BeyondTheBudget_EndsInTheCodedDiagnostic(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var budget = new XPathWorkBudget(1000);
        using var context = new XPathEvaluationContext { WorkBudget = budget };

        var compiled = Flow30Fixture.Compile(expression);
        var exception = await Assert.That(() => compiled.Evaluate(context)).Throws<XPathException>();

        await Assert.That(exception!.Diagnostic.QName).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded);
        await Assert.That(budget.Used).IsLessThan(300_000);
    }

    [Test]
    [Arguments("(for $i in 1 to 3000 return $i) = (for $i in 3001 to 6000 return $i)")]
    public async Task GeneralComparison_BeyondTheBudget_EndsInTheCodedDiagnostic_InCompatibilityMode(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = CompatibilityFixture.TryCompile(expression, compatibility: true, out _);
        var budget = new XPathWorkBudget(100_000);
        using var context = CompatibilityFixture.NewContext();
        context.WorkBudget = budget;

        var exception = await Assert.That(() => compiled!.Evaluate(context)).Throws<XPathException>();

        await Assert.That(exception!.Diagnostic.QName).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded);
        await Assert.That(budget.Used).IsLessThan(300_000);
    }

    [Test]
    public async Task GeneralComparison_BeyondTheBudget_EndsInTheCodedDiagnostic(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var budget = new XPathWorkBudget(100_000);
        using var context = new XPathEvaluationContext { WorkBudget = budget };
        var compiled = Flow30Fixture.Compile("((1 to 3000) ! .) = ((3001 to 6000) ! .)");

        var exception = await Assert.That(() => compiled.Evaluate(context)).Throws<XPathException>();

        await Assert.That(exception!.Diagnostic.QName).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded);
    }

    [Test]
    public async Task Predicate_CancelledToken_StopsTheEvaluation(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        using var context = new XPathEvaluationContext { CancellationToken = source.Token };

        await Assert
            .That(() => Flow30Fixture.Compile("(1 to 100000)[. = 0]").Evaluate(context))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task GeneralComparison_CancelledToken_StopsTheEvaluation(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        using var context = new XPathEvaluationContext { CancellationToken = source.Token };

        await Assert
            .That(() => Flow30Fixture.Compile("((1 to 3000) ! .) = ((3001 to 6000) ! .)").Evaluate(context))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task SimpleMap_CancelledToken_StopsTheEvaluation(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        using var context = new XPathEvaluationContext { CancellationToken = source.Token };

        await Assert
            .That(() => Flow30Fixture.Compile("(1 to 100000) ! (. + 1)").Evaluate(context))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task FunctionItemCalls_AreCharged(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var once = UsedBy("let $f := function($x) { $x } return $f(1)");
        var fourTimes = UsedBy("let $f := function($x) { $x } return ($f(1), $f(1), $f(1), $f(1))");

        await Assert.That(fourTimes - once).IsGreaterThanOrEqualTo(3);
    }

    private static long UsedBy(string expression)
    {
        var budget = new XPathWorkBudget(long.MaxValue);
        using var context = new XPathEvaluationContext { WorkBudget = budget };
        var compiled = FunctionItemFixture.TryCompile(expression, new FunctionItemFixture.Probe(), out _)
            ?? throw new InvalidOperationException(expression);

        _ = compiled.Evaluate(context);

        return budget.Used;
    }
}
