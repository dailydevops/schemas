namespace NetEvolve.Schemas.XPath.Tests.Integration.Conformance;

using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Reporting;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Selections;

public class Qt3Xp3RateTests
{
    [Test]
    public async Task SuiteLabel_NamesTheVersionOfTheTier()
    {
        await Assert.That(Qt3Xp3ConformanceTests.SuiteLabel(Qt3SpecLevel.XPath30)).Contains("XPath 3.0");
        await Assert.That(Qt3Xp3ConformanceTests.SuiteLabel(Qt3SpecLevel.XPath31)).Contains("XPath 3.1");
    }

    [Test]
    public async Task Render_OneItemPerVersion_ShowsTheApplicableCountAndTheTruncatedRate()
    {
        var results30 = Enumerable
            .Range(0, 999)
            .Select(i => new CaseResult($"s/c{i}", "s", CaseOutcome.Pass))
            .Append(new CaseResult("s/fail", "s", CaseOutcome.Fail, "boom"));
        var baseline = new Dictionary<string, KnownFailureBaseline>(StringComparer.Ordinal);

        var item30 = ConformanceRateReporter.Render(
            Qt3Xp3ConformanceTests.SuiteLabel(Qt3SpecLevel.XPath30),
            "net10.0",
            ConformanceReport.Compare(results30, baseline)
        );
        var item31 = ConformanceRateReporter.Render(
            Qt3Xp3ConformanceTests.SuiteLabel(Qt3SpecLevel.XPath31),
            "net10.0",
            ConformanceReport.Compare([new CaseResult("s/a", "s", CaseOutcome.Pass)], baseline)
        );

        await Assert.That(item30).Contains("XPath 3.0").And.Contains("999 of 1000 passed (99.9%)");
        await Assert.That(item31).Contains("XPath 3.1").And.Contains("1 of 1 passed (100.0%)");
    }
}
