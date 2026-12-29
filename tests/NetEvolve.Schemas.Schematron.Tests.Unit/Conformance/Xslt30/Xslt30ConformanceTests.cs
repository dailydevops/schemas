namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Reporting;
using NetEvolve.Schemas.Conformance.Results;

/// <summary>
/// The streaming sets of the W3C XSLT 3.0 test suite, run through the internal stylesheet runner: one test per test set that has a
/// baseline file; it fails on any regression and on any unexpected pass. These tests download the suite, so they run in the conformance job only.
/// </summary>
[Explicit]
[Category(ConformanceCategory.Name)]
public class Xslt30ConformanceTests
{
    /// <summary>The label of the rate row.</summary>
    internal const string Label = "NetEvolve.Schemas.Schematron XSLT 3.0 streaming";

    /// <summary>The test sets are the baseline files, so discovery needs no download.</summary>
    public static IEnumerable<Func<string>> TestSets()
    {
        foreach (var name in Xslt30Suite.LoadBaselines().Keys.OrderBy(name => name, StringComparer.Ordinal))
        {
            yield return () => name;
        }
    }

    [Test]
    [MethodDataSource(nameof(TestSets))]
    public async Task TestSet_MatchesBaseline(string testSet, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var root = await Xslt30Suite.GetRootAsync(cancellationToken);
        var selection = await Xslt30Suite.GetSelectionAsync(cancellationToken);
        var cases = selection.Cases.Where(c => c.TestSet == testSet).ToList();
        var baselines = new Dictionary<string, KnownFailureBaseline>(StringComparer.Ordinal)
        {
            [testSet] = Xslt30Suite.LoadBaselines()[testSet],
        };

        var report = ConformanceReport.Compare(Xslt30Suite.RunAll(cases, root, cancellationToken), baselines);
        ConformanceRateReporter.Collect(Label, TargetFrameworkName.Of(typeof(Xslt30ConformanceTests).Assembly), report);

        await Assert
            .That(report.IsSuccess)
            .IsTrue()
            .Because(report.IsSuccess ? string.Empty : Xslt30FailureMessage.Format(report.TestSets[0]));
    }

    /// <summary>The baseline lists only included cases, each once, in the file of its own test set, and every selected set has a file.</summary>
    [Test]
    public async Task Baseline_ListsOnlyIncludedCases_EachOnceInItsOwnFile(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Xslt30Suite.GetSelectionAsync(cancellationToken);
        var included = new HashSet<string>(selection.Cases.Select(c => c.Id), StringComparer.Ordinal);
        var stray = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var baselines = Xslt30Suite.LoadBaselines();
        foreach (var (testSet, baseline) in baselines)
        {
            foreach (var id in baseline.Ids)
            {
                if (!included.Contains(id) || !id.StartsWith($"{testSet}/", StringComparison.Ordinal) || !seen.Add(id))
                {
                    stray.Add($"{testSet}.txt: {id}");
                }
            }
        }

        await Assert.That(stray).IsEmpty();
        await Assert
            .That(baselines.Keys)
            .IsEquivalentTo(selection.TestSets.Where(s => s.Cases.Count > 0).Select(s => s.Name));
    }

    /// <summary>Every excluded case has a reason, and the exclusions are only the cases of an unmet dependency.</summary>
    [Test]
    public async Task Exclusions_AreOnlyUnmetDependencies_EachWithAReason(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Xslt30Suite.GetSelectionAsync(cancellationToken);

        await Assert.That(selection.Exclusions.All(e => !string.IsNullOrWhiteSpace(e.Reason))).IsTrue();
        await Assert
            .That(selection.Exclusions.Select(e => e.CaseId).Intersect(selection.Cases.Select(c => c.Id)))
            .IsEmpty();
    }

    /// <summary>Counts of the run, stated once: included, excluded, passing, and baselined. It does not add to the rate row.</summary>
    [Test]
    public async Task Run_Counts_AreStated(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var root = await Xslt30Suite.GetRootAsync(cancellationToken);
        var selection = await Xslt30Suite.GetSelectionAsync(cancellationToken);

        var report = ConformanceReport.Compare(
            Xslt30Suite.RunAll(selection.Cases, root, cancellationToken),
            Xslt30Suite.LoadBaselines()
        );
        Console.WriteLine(
            $"XSLT 3.0 streaming sets: included {selection.Cases.Count}, excluded {selection.Exclusions.Count}, {report.Counts}"
        );

        await Assert.That(report.IsSuccess).IsTrue();
    }

    /// <summary>
    /// Regenerates the baseline with the baseline writer; run it with the explicit filter after a deliberate change of the pinned suite,
    /// the selection, the judge, or the engine. It rewrites <c>tests/conformance/baselines/xslt30-streaming</c>.
    /// </summary>
    [Test]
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
