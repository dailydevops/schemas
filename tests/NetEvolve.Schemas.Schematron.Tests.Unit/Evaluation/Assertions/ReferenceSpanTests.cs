namespace NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Assertions;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Testing.Allocations;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Assertions.AssertionModel;

/// <summary>The reference texts of a finding are readable as spans without a string per reference (#1221).</summary>
public class ReferenceSpanTests
{
    [Test]
    public async Task TextSpanAt_EqualsTextAt_ForDiagnosticsAndProperties()
    {
        var sink = new ComparingSink();
        using var h = new AssertionHarness(
            diagnostics:
            [
                Diagnostic("d1", Message("first")),
                Diagnostic("d2", Message(Text("second "), ValueOf("id"))),
            ],
            properties: [Property("p1", Message(Text("p="), Name())), Property("p2", Message("two"))],
            sink: sink
        );
        h.Binding.Texts["id"] = "7";
        var assertion = h.Compile(
            MakeAssert("false", Message("m"), diagnostics: ["d1", "d2"], properties: ["p2", "p1"])
        );

        _ = h.Evaluate(assertion);

        await Assert
            .That(sink.Seen)
            .IsEquivalentTo(["d:first|first", "d:second 7|second 7", "p:two|two", "p:p=order|p=order"]);
    }

    [Test]
    public async Task TextSpanAt_AReferenceOverTheLimitIsDropped_TheOthersStayAligned()
    {
        var sink = new ComparingSink();
        using var h = new AssertionHarness(
            diagnostics: [Diagnostic("d1", Message("abcdefghij")), Diagnostic("d2", Message("xyz"))],
            maxTextLength: 4,
            sink: sink
        );
        var assertion = h.Compile(MakeAssert("false", Message("m"), diagnostics: ["d1", "d2"]));

        _ = h.Evaluate(assertion);

        await Assert.That(sink.Seen).IsEquivalentTo(["d:xyz|xyz"]);
    }

    [Test]
    public async Task TextSpanAt_AllocatesLessThanTextAt()
    {
        var spans = new ReadingSink(useSpans: true);
        var strings = new ReadingSink(useSpans: false);
        using var spanHarness = Harness(spans, out var spanAssertion);
        using var stringHarness = Harness(strings, out var stringAssertion);

        var spanBytes = AllocationAssert.Measure(() => spanHarness.Evaluate(spanAssertion));
        var stringBytes = AllocationAssert.Measure(() => stringHarness.Evaluate(stringAssertion));

        await Assert.That(spanBytes).IsLessThan(stringBytes);
        await Assert.That(spans.Total).IsGreaterThan(0);
        await Assert.That(spans.Total).IsEqualTo(strings.Total);
    }

    private static AssertionHarness Harness(ISchematronReportSink sink, out CompiledAssertion assertion)
    {
        var h = new AssertionHarness(
            diagnostics: [Diagnostic("d1", Message("first diagnostic text")), Diagnostic("d2", Message("second one"))],
            properties: [Property("p1", Message("a property value"))],
            maxIssues: 1_000_000,
            sink: sink
        );
        assertion = h.Compile(MakeAssert("false", Message("m"), diagnostics: ["d1", "d2"], properties: ["p1"]));
        return h;
    }

    private sealed class ReadingSink(bool useSpans) : NoOpSink
    {
        internal int Total { get; private set; }

        public override void Finding(in SchematronFinding finding)
        {
            for (var i = 0; i < finding.Diagnostics.Count; i++)
            {
                Total += useSpans ? finding.Diagnostics.TextSpanAt(i).Length : finding.Diagnostics.TextAt(i).Length;
            }

            for (var i = 0; i < finding.Properties.Count; i++)
            {
                Total += useSpans ? finding.Properties.TextSpanAt(i).Length : finding.Properties.TextAt(i).Length;
            }
        }
    }

    private sealed class ComparingSink : NoOpSink
    {
        internal List<string> Seen { get; } = [];

        public override void Finding(in SchematronFinding finding)
        {
            for (var i = 0; i < finding.Diagnostics.Count; i++)
            {
                Seen.Add($"d:{finding.Diagnostics.TextSpanAt(i).ToString()}|{finding.Diagnostics.TextAt(i)}");
            }

            for (var i = 0; i < finding.Properties.Count; i++)
            {
                Seen.Add($"p:{finding.Properties.TextSpanAt(i).ToString()}|{finding.Properties.TextAt(i)}");
            }
        }
    }

    private abstract class NoOpSink : ISchematronReportSink
    {
        public void Begin(in SchematronRunInfo info) { }

        public void ActivePattern(in SchematronPatternEvent pattern) { }

        public void FiredRule(in SchematronRuleEvent rule) { }

        public void ErrorOccurred(in SchematronErrorEvent errorEvent) { }

        public void Finish(in SchematronRunSummary summary) { }

        public abstract void Finding(in SchematronFinding finding);
    }
}
