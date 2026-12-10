namespace NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns;

using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Schematron.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns.PatternModel;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns.PatternTree;

/// <summary>The evaluator builds and delivers the pattern and fired-rule events only when a report sink consumes them (#1219).</summary>
public class SinkGatedEventsTests
{
    [Test]
    public async Task Evaluate_WithoutSink_DeliversNoPatternAndRuleEvents()
    {
        var events = new CountingEvents(hasSink: false);

        var (patterns, rules) = Run(events);

        await Assert.That(patterns).IsEqualTo(0);
        await Assert.That(rules).IsEqualTo(0);
    }

    [Test]
    public async Task Evaluate_WithSink_DeliversPatternAndRuleEvents()
    {
        var events = new CountingEvents(hasSink: true);

        var (patterns, rules) = Run(events);

        await Assert.That(patterns).IsEqualTo(1);
        await Assert.That(rules).IsEqualTo(2);
    }

    private static (int Patterns, int Rules) Run(CountingEvents events)
    {
        var schema = Schema(Pattern("p", Rule("r1", "a", Holds()), Rule("r2", "b", Fails("boom"))));
        using var h = new PatternHarness(schema, E("a", E("b")));
        var evaluator = new PatternEvaluator(
            h.Matcher,
            h.Run,
            h.Binder,
            h.Assertions,
            events,
            h.Problems,
            null,
            default
        );

        _ = evaluator.Evaluate(h.Sets, h.Document);

        return (events.Patterns, events.Rules);
    }

    private sealed class CountingEvents(bool hasSink) : IEvaluationEvents
    {
        public int Patterns { get; private set; }

        public int Rules { get; private set; }

        public bool HasSink { get; } = hasSink;

        public bool WantsLocationPath => false;

        public bool HasDroppedError => false;

        public ValidationIssue? Map(bool isReport, string constraint, string message, DocumentLocation location)
        {
            return null;
        }

        public void Begin(in SchematronRunInfo info) { }

        public void ActivePattern(in SchematronPatternEvent pattern) => Patterns++;

        public void FiredRule(in SchematronRuleEvent rule) => Rules++;

        public void Finding(in SchematronFinding finding) { }

        public void ErrorOccurred(in SchematronErrorEvent errorEvent) { }

        public void Finish(in SchematronRunSummary summary) { }
    }
}
