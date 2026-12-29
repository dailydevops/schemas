namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The baseline writer entry point. It is not in the conformance class and has no <c>Conformance</c> category, so the conformance job never runs it
/// (it rewrites the files that the conformance tests read).
/// </summary>
public class Xslt30BaselineRegenerationTests
{
    /// <summary>
    /// Regenerates the baseline with the baseline writer; run it with the explicit filter after a deliberate change of the pinned suite,
    /// the selection, the judge, or the engine. It rewrites <c>tests/conformance/baselines/xslt30-streaming</c>.
    /// </summary>
    [Test]
    [Explicit]
    public async Task Baseline_Regenerate(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var root = await Xslt30Suite.GetRootAsync(cancellationToken);
        var selection = await Xslt30Suite.GetSelectionAsync(cancellationToken);
        var results = new List<(Xslt30Case, Xslt30Verdict)>();
        foreach (var testCase in selection.Cases)
        {
            results.Add((testCase, Xslt30Suite.Run(testCase, root, cancellationToken)));
        }

        Xslt30BaselineWriter.Write(Xslt30Suite.BaselineDirectory, results);
        foreach (
            var group in results
                .Where(r => !r.Item2.Passed)
                .GroupBy(r => Xslt30FailureMessage.Summarize(r.Item2.Reason), StringComparer.Ordinal)
                .OrderByDescending(g => g.Count())
                .Take(25)
        )
        {
            Console.WriteLine($"{group.Count(), 5}  {group.Key}");
            Console.WriteLine($"       e.g. {group.First().Item1.Id}: {group.First().Item2.Reason}");
        }

        await Assert
            .That(Xslt30Suite.LoadBaselines().Count)
            .IsEqualTo(selection.TestSets.Count(s => s.Cases.Count > 0));
    }
}
