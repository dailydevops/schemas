namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Conformance;

using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Reporting;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Engine;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

/// <summary>
/// The QT3 XQuery 1.0 run: one test per test set that has a baseline file; it fails on any regression and on any unexpected pass. The rate
/// of the whole run is one row of the job summary, <see cref="Label"/>. These tests download the suite, so they run in the conformance job only.
/// </summary>
[Explicit]
[Category(ConformanceCategory.Name)]
public class Qt3Xq10ConformanceTests
{
    /// <summary>The label of the rate row: one rate for XQuery 1.0.</summary>
    internal const string Label = "NetEvolve.Schemas.XQuery XQuery 1.0";

    /// <summary>The test sets are the baseline files, so discovery needs no download; a missing file fails the baseline test.</summary>
    public static IEnumerable<Func<string>> TestSets()
    {
        foreach (var name in Qt3Xq10Suite.LoadBaselines().Keys.OrderBy(name => name, StringComparer.Ordinal))
        {
            yield return () => name;
        }
    }

    [Test]
    [MethodDataSource(nameof(TestSets))]
    public async Task TestSet_MatchesBaseline(string testSet, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xq10Suite.GetSelectionAsync(cancellationToken);
        var engine = await Qt3Xq10Engine.GetSharedAsync(cancellationToken);
        var baselines = new Dictionary<string, KnownFailureBaseline>(StringComparer.Ordinal)
        {
            [testSet] = Qt3Xq10Suite.LoadBaselines()[testSet],
        };

        var report = Run(OfTestSet(selection, testSet), engine, baselines);

        await Assert
            .That(report.IsSuccess)
            .IsTrue()
            .Because(report.IsSuccess ? string.Empty : Qt3FailureMessage.Format(report.TestSets[0]));
    }

    /// <summary>A test set whose cases are all excluded has no baseline file; its skipped cases still count in the rate.</summary>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Test]
    public async Task TestSetsWithoutIncludedCases_AreReportedAsSkipped(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xq10Suite.GetSelectionAsync(cancellationToken);
        var included = new HashSet<string>(selection.Cases.SelectedTestSets, StringComparer.Ordinal);
        var excludedOnly = new List<Qt3Exclusion>();
        foreach (var exclusion in selection.Cases.Excluded)
        {
            if (!included.Contains(Qt3Xq10Run.TestSetOf(exclusion.CaseId)))
            {
                excludedOnly.Add(exclusion);
            }
        }

        var report = Run(
            new Qt3Xq10Selection(new Qt3Selection([], excludedOnly), 0),
            await Qt3Xq10Engine.GetSharedAsync(cancellationToken),
            new Dictionary<string, KnownFailureBaseline>(StringComparer.Ordinal)
        );

        await Assert.That(report.IsSuccess).IsTrue();
        await Assert.That(report.Counts.Skipped).IsEqualTo(excludedOnly.Count);
    }

    /// <summary>Runs the whole selection once and states included, excluded, passing, and baselined cases; it does not add to the rate row.</summary>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Test]
    public async Task Run_Counts_AreStated(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xq10Suite.GetSelectionAsync(cancellationToken);

        var result = Qt3Xq10Run.Execute(
            selection,
            await Qt3Xq10Engine.GetSharedAsync(cancellationToken),
            Qt3Xq10Suite.LoadBaselines()
        );
        Console.WriteLine($"QT3 XQuery 1.0: {result.Counts}");

        await Assert.That(result.Report.IsSuccess).IsTrue();
        await Assert.That(result.Counts.Included).IsEqualTo(result.Counts.Passing + result.Counts.Baselined);
        await Assert.That(result.Counts.Excluded).IsGreaterThan(0);
    }

    [Test]
    public async Task Baseline_ListsOnlyIncludedCases_EachOnceInItsOwnFile(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xq10Suite.GetSelectionAsync(cancellationToken);
        var included = new HashSet<string>(selection.Cases.Selected.Select(c => c.Id), StringComparer.Ordinal);
        var stray = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var baselines = Qt3Xq10Suite.LoadBaselines();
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
        await Assert.That(baselines.Keys).IsEquivalentTo(selection.Cases.SelectedTestSets);
    }

    private static ConformanceReport Run(
        Qt3Xq10Selection selection,
        IQt3Engine engine,
        IReadOnlyDictionary<string, KnownFailureBaseline> baselines
    )
    {
        var report = Qt3Xq10Run.Execute(selection, engine, baselines).Report;
        ConformanceRateReporter.Collect(
            Label,
            TargetFrameworkName.Of(typeof(Qt3Xq10ConformanceTests).Assembly),
            report
        );
        return report;
    }

    private static Qt3Xq10Selection OfTestSet(Qt3Xq10Selection selection, string testSet) =>
        new(
            new Qt3Selection(
                selection.Cases.SelectedIn(testSet),
                [.. selection.Cases.Excluded.Where(e => Qt3Xq10Run.TestSetOf(e.CaseId) == testSet)]
            ),
            0
        );
}
