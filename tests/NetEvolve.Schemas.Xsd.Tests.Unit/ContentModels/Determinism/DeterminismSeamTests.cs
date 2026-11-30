namespace NetEvolve.Schemas.Xsd.Tests.Unit.ContentModels.Determinism;

using System.Linq;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Xsd.ContentModels.Determinism;
using NetEvolve.Schemas.Xsd.Diagnostics;
using static NetEvolve.Schemas.Xsd.Tests.Unit.ContentModels.Automaton.AutomatonTestKit;
using static NetEvolve.Schemas.Xsd.Tests.Unit.ContentModels.Determinism.DeterminismKit;

public class DeterminismSeamTests
{
    [Test]
    public async Task Seam_Checker_ReportsThroughTheReporter_AndReturnsTheVerdict()
    {
        var check = new DeterminismChecker();
        var ambiguous = Cho(El(A), El(A));
        var deterministic = Seq(El(A), El(B));
        var collector = new ValidationIssueCollector(ValidationLimits.Default);
        var reporter = new XsdIssueReporter(collector);

        var first = check.Check(Compile(ambiguous), Terms(ambiguous), NameOf, reporter, Locate(99));
        var second = check.Check(Compile(deterministic), Terms(deterministic), NameOf, reporter, Locate(99));
        var issues = collector.ToResult().Issues;

        await Assert.That(check).IsAssignableTo<IDeterminismCheck>();
        await Assert.That(first).IsFalse();
        await Assert.That(second).IsTrue();
        await Assert.That(issues).Count().IsEqualTo(1);
        await Assert.That(issues[0].Code).IsEqualTo(XsdRuleCodes.CosNonambig);
    }

    [Test]
    public async Task Seam_Checker_ReusedAcrossModels_ReportsLikeAFreshCheckerPerModel()
    {
        // Models of different sizes in an order that would expose state left behind: counters, a wildcard, a model above the
        // ceiling, an ambiguous model, then small clean ones.
        var nested = El(A, 2, 9);
        for (var i = 0; i < 12; i++)
        {
            nested = Seq(2, 9, nested);
        }

        var models = new[]
        {
            Seq(El(A, 2, 3), El(A)),
            Seq(El(A), El(B), El(C)),
            Cho(El(A), Wild(2, "##any")),
            nested,
            Cho(Seq(El(A), El(B)), Seq(El(A), El(C))),
            Seq(El(A), El(B)),
            Seq(Seq(2, 3, El(A), El(B)), El(C, 0, 1), El(A)),
            El(A),
            Seq(El(A, 0, Unbounded), El(A)),
        };
        var reused = new DeterminismChecker();

        foreach (var root in models)
        {
            var expected = Check(root);
            var collector = new ValidationIssueCollector(ValidationLimits.Default);
            var actual = reused.Check(Compile(root), Terms(root), NameOf, new XsdIssueReporter(collector), Locate(99));
            var issues = collector.ToResult().Issues;

            await Assert.That(actual).IsEqualTo(expected.Deterministic);
            await Assert
                .That(issues.Select(i => i.Code + "@" + i.Location + ":" + i.Message))
                .IsEquivalentTo(expected.Issues.Select(i => i.Code + "@" + i.Location + ":" + i.Message));
        }
    }
}
