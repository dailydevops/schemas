namespace NetEvolve.Schemas.XPath.Tests.Unit.Limits;

using System;
using System.Threading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The run work budget (#641): units charged per visited node, function call, and iteration, and the cancellation token.</summary>
public class WorkBudgetTests
{
    private static XPathEvaluationContext NewContext(XPathWorkBudget? budget, CancellationTokenSource? source = null)
    {
        var context = new XPathEvaluationContext { WorkBudget = budget, CancellationToken = source?.Token ?? default };
        context.SetContextItem(XdmItem.FromNode(AxisFixture.Node("a")));
        return context;
    }

    [Test]
    public async Task Charge_UpToTheLimit_StaysWithinBudget_AndBeyondExhausts(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var budget = new XPathWorkBudget(3);

        await Assert.That(budget.Charge(3)).IsTrue();
        await Assert.That(budget.IsExhausted).IsFalse();
        await Assert.That(budget.Charge(1)).IsFalse();
        await Assert.That(budget.IsExhausted).IsTrue();
        await Assert.That(budget.Used).IsEqualTo(4);
        await Assert.That(budget.Limit).IsEqualTo(3);
    }

    [Test]
    public async Task Charge_NegativeUnits_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var budget = new XPathWorkBudget(3);

        await Assert.That(() => budget.Charge(-1)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Path_ChargesTheVisitedNodes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var budget = new XPathWorkBudget(long.MaxValue);
        using var context = NewContext(budget);

        _ = XPathExpression.Compile("descendant::node()", AxisFixture.Statics).Evaluate(context);

        await Assert.That(budget.Used).IsGreaterThanOrEqualTo(10);
    }

    [Test]
    public async Task Path_OneLargeStep_IsCutOffMidWalk(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = AxisFixture.Build(fanOut: 100);
        var budget = new XPathWorkBudget(1500);
        using var context = new XPathEvaluationContext { WorkBudget = budget };
        context.SetContextItem(XdmItem.FromNode(new XPathNode(tree.Document)));

        var result = XPathExpression.Compile("descendant::node()", AxisFixture.Statics).TryEvaluate(context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(budget.Used).IsLessThan(5000);
    }

    [Test]
    [Arguments("descendant::node()[true()]")]
    [Arguments("descendant::*[position() > 0]")]
    [Arguments("//@*")]
    [Arguments("descendant-or-self::node()/@*")]
    public async Task Path_LargeStepWithoutDirectDelivery_IsCutOffMidWalk(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = AxisFixture.Build(fanOut: 100);
        var budget = new XPathWorkBudget(1500);
        using var context = new XPathEvaluationContext { WorkBudget = budget };
        context.SetContextItem(XdmItem.FromNode(new XPathNode(tree.Document)));

        var result = XPathExpression.Compile(expression, AxisFixture.Statics).TryEvaluate(context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(result.Diagnostic.QName).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded);
        await Assert.That(budget.Used).IsLessThan(5000);
    }

    [Test]
    public async Task Path_IndexedDescendantAttributes_AreCharged(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = AxisFixture.Build(fanOut: 100);
        var budget = new XPathWorkBudget(1);
        using var context = new XPathEvaluationContext { WorkBudget = budget };
        context.SetContextItem(XdmItem.FromNode(new XPathNode(tree.Document)));

        var result = XPathExpression.Compile("//@id", AxisFixture.Statics).TryEvaluate(context);

        await Assert.That(result.Diagnostic.QName).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded);
    }

    [Test]
    public async Task Path_BeyondTheBudget_EndsInTheCodedDiagnostic(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = NewContext(new XPathWorkBudget(2));

        var result = XPathExpression.Compile("descendant::node()", AxisFixture.Statics).TryEvaluate(context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(result.Diagnostic.QName).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded);
        await Assert.That(result.Diagnostic.Kind).IsEqualTo(XPathErrorKind.Engine);
    }

    [Test]
    public async Task FunctionCalls_AreCharged(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var budget = new XPathWorkBudget(long.MaxValue);
        using var context = NewContext(budget);

        _ = XPathExpression.Compile("string-length('a') + string-length('b')").Evaluate(context);

        await Assert.That(budget.Used).IsGreaterThanOrEqualTo(2);
    }

    [Test]
    public async Task ForIterations_AreCharged_AndBeyondTheBudgetEnd(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = NewContext(new XPathWorkBudget(5));

        var result = XPathExpression.Compile("for $i in 1 to 100 return $i").TryEvaluate(context);

        await Assert.That(result.Diagnostic.QName).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded);
    }

    [Test]
    public async Task NoBudget_EvaluatesAsBefore(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = NewContext(null);

        var result = XPathExpression.Compile("count(descendant::node())", AxisFixture.Statics).Evaluate(context);

        await Assert.That(result.Count).IsEqualTo(1);
    }

    [Test]
    public async Task CancelledToken_StopsTheEvaluation_WithinTheCheckInterval(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        using var context = NewContext(null, source);

        await Assert
            .That(() => XPathExpression.Compile("for $i in 1 to 5000 return $i").Evaluate(context))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Budget_AndToken_StayThroughReset(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var budget = new XPathWorkBudget(1);
        using var source = new CancellationTokenSource();
        using var context = NewContext(budget, source);

        context.Reset();

        await Assert.That(context.WorkBudget).IsSameReferenceAs(budget);
        await Assert.That(context.CancellationToken).IsEqualTo(source.Token);
    }
}
