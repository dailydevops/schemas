namespace NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns;

using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns.PatternModel;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns.PatternTree;

/// <summary>The run-wide evaluation budget of the pattern evaluator (design #150 EP-16, P-X5).</summary>
public class EvaluationBudgetTests
{
    [Test]
    public async Task Budget_ChargedPerNodeAndFiring()
    {
        var budget = new EvaluationBudget(1_000);
        var schema = Schema(Pattern("p", Rule("r1", "a", Holds())));
        using var h = new PatternHarness(schema, E("a", E("b")), budget: budget);

        var summary = h.Evaluate();

        // Three visited nodes (document, a, b) and one firing of r1.
        await Assert.That(summary.IsTruncated).IsFalse();
        await Assert.That(budget.Used).IsEqualTo(4);
    }

    [Test]
    public async Task Work_SharesTheUnitsWithTheXPathWorkBudget()
    {
        var budget = new EvaluationBudget(10);

        _ = budget.Work.Charge(4);
        _ = budget.Charge(1);

        await Assert.That(budget.Used).IsEqualTo(5);
        await Assert.That(budget.Work.Used).IsEqualTo(5);
        await Assert.That(budget.Work.Limit).IsEqualTo(10);
    }

    [Test]
    public async Task Budget_SpentByXPathEvaluation_StopsTheNextPatternWithNes3503()
    {
        var budget = new EvaluationBudget(1);
        var schema = Schema(Pattern("p", Rule("r1", "a", Holds())));
        using var h = new PatternHarness(schema, E("a"), budget: budget);
        using var run = (XPathQueryRun)
            new XPathQueryBinding("xpath2", allowsXsltInstructions: false).BeginRun(
                new QueryResources(DenyAllResourceResolver.Instance),
                default
            );
        run.WorkBudget = budget.Work;
        var scope = new QueryStaticScope([], [], "file:///x.xml", SchematronEdition.Iso2016, null);
        _ = new XPathQueryBinding("xpath2", allowsXsltInstructions: false).TryCompile(
            "count(//*) = 2".AsSpan(),
            QueryExpressionKind.Boolean,
            scope,
            out var expression,
            out _
        );

        var status = run.TryEvaluateBoolean(expression, new QueryFocus(h.Document, 1, 1), out _);
        var summary = h.Evaluate();

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(budget.IsExhausted).IsTrue();
        await Assert.That(summary.StopCode).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
        await Assert.That(h.Log.Sequence).DoesNotContain("fired:r1");
    }

    [Test]
    public async Task Budget_IsCumulativeAcrossEvaluations()
    {
        var budget = new EvaluationBudget(1_000);
        var schema = Schema(Pattern("p", Rule("r1", "a", Holds())));
        using var h = new PatternHarness(schema, E("a", E("b")), budget: budget);

        _ = h.Evaluate();
        _ = h.Evaluate();

        await Assert.That(budget.Used).IsEqualTo(8);
    }

    [Test]
    public async Task Budget_Breach_ReportsNes3503_ResultIsInvalid()
    {
        var budget = new EvaluationBudget(2);
        var schema = Schema(Pattern("p", Rule("r1", "item", Holds())));
        using var h = new PatternHarness(schema, Wide(50), budget: budget);

        var summary = h.Evaluate();

        await Assert.That(summary.IsTruncated).IsTrue();
        await Assert.That(summary.StopCode).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
        var result = h.Collector.ToResult();
        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Count).IsEqualTo(1);
        await Assert.That(result.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
        await Assert.That(result.Issues[0].Severity).IsEqualTo(IssueSeverity.Error);
        await Assert.That(h.Matcher.MatchCalls).IsLessThan(50);
    }

    [Test]
    public async Task Budget_Breach_StopsTheRemainingPatterns()
    {
        // Two patterns share one traversal that offers only the candidate node a: one node and one firing spend the budget of 1 in p1.
        var budget = new EvaluationBudget(1);
        var schema = Schema(Pattern("p1", Rule("r1", "a", Holds())), Pattern("p2", Rule("r2", "a", Holds())));
        using var h = new PatternHarness(schema, E("a"), budget: budget);

        var summary = h.Evaluate();

        await Assert.That(summary.StopCode).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
        await Assert.That(h.Log.Events).DoesNotContain("pattern:p2");
    }

    [Test]
    public async Task Budget_Breach_AtFiring_StopsAfterTheNodeCharge()
    {
        // Document and a are two nodes; the firing of r1 is the third charge.
        var budget = new EvaluationBudget(2);
        var schema = Schema(Pattern("p", Rule("r1", "a", Fails("x"))));
        using var h = new PatternHarness(schema, E("a"), budget: budget);

        var summary = h.Evaluate();

        await Assert.That(summary.StopCode).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
        await Assert.That(h.Log.Sequence).DoesNotContain("fired:r1");
    }

    [Test]
    public async Task Budget_Charge_AtTheLimit_IsAllowed_AboveIsNot()
    {
        var budget = new EvaluationBudget(3);

        await Assert.That(budget.Charge(3)).IsTrue();
        await Assert.That(budget.IsExhausted).IsFalse();
        await Assert.That(budget.Charge(1)).IsFalse();
        await Assert.That(budget.IsExhausted).IsTrue();
        await Assert.That(budget.Used).IsEqualTo(4);
    }
}
