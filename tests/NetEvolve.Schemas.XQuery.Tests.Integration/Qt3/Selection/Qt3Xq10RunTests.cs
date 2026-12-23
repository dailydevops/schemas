namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using static NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner.Qt3Fixtures;

/// <summary>A regression and an unexpected pass each fail the run; the excluded cases are skipped without running the engine.</summary>
public class Qt3Xq10RunTests
{
    private static Qt3Xq10Selection Suite()
    {
        using var temp = new TempDirectory();
        return Qt3Xq10Selector.Select(
            WriteSuite(
                temp,
                (
                    "set",
                    Dependency("spec", "XQ10+")
                        + TestCase("passes", result: "<assert-true/>")
                        + TestCase("fails", result: "<assert-false/>")
                        + TestCase("schema", Dependency("feature", "schemaImport"))
                ),
                ("other", Dependency("spec", "XQ30+") + TestCase("later"))
            )
        );
    }

    // The engine answers true for every case: "passes" passes, "fails" (assert-false) fails.
    private static FakeEngine Engine() => new(_ => EngineResult.Value(true));

    private static Dictionary<string, KnownFailureBaseline> Baselines(params string[] ids) =>
        new(StringComparer.Ordinal) { ["set"] = KnownFailureBaseline.Parse(string.Join('\n', ids)) };

    [Test]
    public async Task Execute_FailingCaseOutsideTheBaseline_IsARegressionAndFailsTheRun()
    {
        var result = Qt3Xq10Run.Execute(Suite(), Engine(), Baselines());

        await Assert.That(result.Report.IsSuccess).IsFalse();
        await Assert.That(result.Report.TestSets[0].Regressions).IsEquivalentTo(["set/fails"]);
        await Assert.That(result.Counts.Regressions).IsEqualTo(1);
    }

    [Test]
    public async Task Execute_PassingCaseInTheBaseline_IsAnUnexpectedPassAndFailsTheRun()
    {
        var result = Qt3Xq10Run.Execute(Suite(), Engine(), Baselines("set/fails", "set/passes"));

        await Assert.That(result.Report.IsSuccess).IsFalse();
        await Assert.That(result.Report.TestSets[0].UnexpectedPasses).IsEquivalentTo(["set/passes"]);
        await Assert.That(result.Counts.UnexpectedPasses).IsEqualTo(1);
        await Assert.That(Qt3FailureMessage.Format(result.Report.TestSets[0])).Contains("set/passes");
    }

    [Test]
    public async Task Execute_FailureListedInTheBaseline_Succeeds()
    {
        var result = Qt3Xq10Run.Execute(Suite(), Engine(), Baselines("set/fails"));

        await Assert.That(result.Report.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Execute_Counts_StateIncludedExcludedPassingAndBaselined()
    {
        var result = Qt3Xq10Run.Execute(Suite(), Engine(), Baselines("set/fails"));

        await Assert.That(result.Counts.Included).IsEqualTo(2);
        await Assert.That(result.Counts.Excluded).IsEqualTo(1);
        await Assert.That(result.Counts.Passing).IsEqualTo(1);
        await Assert.That(result.Counts.Baselined).IsEqualTo(1);
        await Assert.That(result.Counts.NotApplicable).IsEqualTo(1);
    }

    [Test]
    public async Task Execute_ExcludedCase_IsSkippedWithItsReasonAndNeverReachesTheEngine()
    {
        var engine = Engine();

        var result = Qt3Xq10Run.Execute(Suite(), engine, Baselines("set/fails"));

        await Assert.That(engine.Calls).IsEqualTo(2);
        await Assert.That(result.Report.Counts.Skipped).IsEqualTo(1);
        var skipped = result.Report.TestSets[0].Cases.Single(c => c.Outcome == CaseOutcome.Skipped);
        await Assert.That(skipped.CaseId).IsEqualTo("set/schema");
        await Assert.That(skipped.Reason).Contains("schemaImport");
    }

    [Test]
    public async Task Execute_TestSetThatIsExcludedAsAWhole_StillAppearsInTheReport()
    {
        using var temp = new TempDirectory();
        var selection = Qt3Xq10Selector.Select(
            WriteSuite(
                temp,
                ("all-schema", Dependency("spec", "XQ10+") + Dependency("feature", "schemaImport") + TestCase("a"))
            )
        );

        var result = Qt3Xq10Run.Execute(selection, Engine(), new Dictionary<string, KnownFailureBaseline>());

        await Assert.That(result.Report.TestSets.Select(s => s.TestSet)).IsEquivalentTo(["all-schema"]);
        await Assert.That(result.Report.Counts.Skipped).IsEqualTo(1);
        await Assert.That(result.Report.IsSuccess).IsTrue();
    }
}
