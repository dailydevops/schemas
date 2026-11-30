namespace NetEvolve.Schemas.Xsd.Tests.Unit.ContentModels.Determinism;

using System.Collections.Generic;
using System.Linq;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Xsd.ContentModels.Automaton;
using NetEvolve.Schemas.Xsd.ContentModels.Determinism;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Tests.Unit.ContentModels.Automaton;
using static NetEvolve.Schemas.Xsd.Tests.Unit.ContentModels.Automaton.AutomatonTestKit;
using static NetEvolve.Schemas.Xsd.Tests.Unit.ContentModels.Determinism.DeterminismKit;

public class DeterminismScratchReuseTests
{
    // Counter-free and counted models, ambiguous and deterministic ones, in an order that moves the position count up and down.
    private static AutomatonParticle[] Models() =>
        [
            Seq(El(A), El(B), El(C)),
            Cho(El(A), El(A)),
            Seq(El(A, 0, 1), El(A)),
            El(A),
            Seq(El(A, 2, 3), El(B)),
            Seq(El(A, 0, Unbounded), El(A)),
            Seq(El(A), El(A)),
            Cho(Seq(El(A), El(B)), Seq(El(A), El(C))),
            Seq(El(A, 1, 5), El(B, 2, Unbounded), El(C)),
            Seq(El(A), El(B)),
            Seq(Wild(1, "##any", 0, 1), El(A)),
            Seq(El(A), El(B), El(C), El(D), El(1)),
        ];

    [Test]
    public async Task Checker_ReusedAcrossModels_ReportsWhatAFreshCheckReports()
    {
        var checker = new DeterminismChecker();

        foreach (var root in Models())
        {
            var fresh = Check(root);

            var model = AutomatonTestKit.Compile(root);
            var collector = new ValidationIssueCollector(ValidationLimits.Default);
            var deterministic = checker.Check(model, Terms(root), NameOf, new XsdIssueReporter(collector), Locate(99));
            var issues = collector.ToResult().Issues;

            await Assert.That(deterministic).IsEqualTo(fresh.Deterministic);
            await Assert
                .That(issues.Select(i => i.Code + "|" + i.Message).ToArray())
                .IsEquivalentTo(fresh.Issues.Select(i => i.Code + "|" + i.Message).ToArray());
        }
    }

    [Test]
    public async Task Checker_ReusedAcrossModels_DoesNotLeakPairsOrStates()
    {
        var checker = new DeterminismChecker();
        var verdicts = new List<bool>();

        // An ambiguous model first, then deterministic ones: no pair may survive into the next model.
        foreach (var root in new[] { Cho(El(A), El(A)), Seq(El(A), El(B)), Seq(El(A, 2, 3), El(B)), El(A) })
        {
            var collector = new ValidationIssueCollector(ValidationLimits.Default);
            verdicts.Add(
                checker.Check(
                    AutomatonTestKit.Compile(root),
                    Terms(root),
                    NameOf,
                    new XsdIssueReporter(collector),
                    Locate(99)
                )
            );
        }

        await Assert.That(verdicts.ToArray()).IsEquivalentTo([false, true, true, true]);
    }
}
