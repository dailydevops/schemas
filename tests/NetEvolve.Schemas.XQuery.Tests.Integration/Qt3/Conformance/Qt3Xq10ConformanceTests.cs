namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Conformance;

using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Reporting;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Engine;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

/// <summary>
/// The QT3 XQuery 1.0, 3.0 and 3.1 runs: one test per level and test set that has a baseline file; it fails on any regression and on any
/// unexpected pass. The rate of each level is one row of the job summary, <see cref="LabelOf"/>. These tests download the suite, so they run in the conformance job only.
/// </summary>
[Explicit]
[Category(ConformanceCategory.Name)]
public class Qt3Xq10ConformanceTests
{
    /// <summary>The label of the rate row of a level.</summary>
    /// <param name="level">The language level.</param>
    /// <returns>The label.</returns>
    internal static string LabelOf(XQueryVersion level) =>
        level switch
        {
            XQueryVersion.V40 => "NetEvolve.Schemas.XQuery XQuery 4.0",
            XQueryVersion.V31 => "NetEvolve.Schemas.XQuery XQuery 3.1",
            XQueryVersion.V30 => "NetEvolve.Schemas.XQuery XQuery 3.0",
            _ => "NetEvolve.Schemas.XQuery XQuery 1.0",
        };

    /// <summary>The test sets are the baseline files, so discovery needs no download; a missing file fails the baseline test.</summary>
    public static IEnumerable<Func<(XQueryVersion, string)>> TestSets()
    {
        // Only the levels with a QT3 selection and baselines of their own, not every value of the enum.
        foreach (var level in new[] { XQueryVersion.V10, XQueryVersion.V30 })
        {
            foreach (var name in Qt3Xq10Suite.LoadBaselines(level).Keys.OrderBy(name => name, StringComparer.Ordinal))
            {
                yield return () => (level, name);
            }
        }
    }

    [Test]
    [MethodDataSource(nameof(TestSets))]
    public async Task TestSet_MatchesBaseline(XQueryVersion level, string testSet, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xq10Suite.GetSelectionAsync(level, cancellationToken);
        var engine = await Qt3Xq10Engine.GetSharedAsync(level, cancellationToken);
        var baselines = new Dictionary<string, KnownFailureBaseline>(StringComparer.Ordinal)
        {
            [testSet] = Qt3Xq10Suite.LoadBaselines(level)[testSet],
        };

        var report = Run(level, OfTestSet(selection, testSet), engine, baselines);

        await Assert
            .That(report.IsSuccess)
            .IsTrue()
            .Because(report.IsSuccess ? string.Empty : Qt3FailureMessage.Format(report.TestSets[0]));
    }

    /// <summary>A test set whose cases are all excluded has no baseline file; its skipped cases still count in the rate.</summary>
    /// <param name="level">The language level.</param>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Test]
    [Arguments(XQueryVersion.V10)]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task TestSetsWithoutIncludedCases_AreReportedAsSkipped(
        XQueryVersion level,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xq10Suite.GetSelectionAsync(level, cancellationToken);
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
            level,
            new Qt3Xq10Selection(new Qt3Selection([], excludedOnly), 0),
            await Qt3Xq10Engine.GetSharedAsync(level, cancellationToken),
            new Dictionary<string, KnownFailureBaseline>(StringComparer.Ordinal)
        );

        await Assert.That(report.IsSuccess).IsTrue();
        await Assert.That(report.Counts.Skipped).IsEqualTo(excludedOnly.Count);
    }

    /// <summary>Runs the whole selection once and states included, excluded, passing, and baselined cases; it does not add to the rate row.</summary>
    /// <param name="level">The language level.</param>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>A task that completes when the check is done.</returns>
    [Test]
    [Arguments(XQueryVersion.V10)]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Run_Counts_AreStated(XQueryVersion level, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xq10Suite.GetSelectionAsync(level, cancellationToken);

        var result = Qt3Xq10Run.Execute(
            selection,
            await Qt3Xq10Engine.GetSharedAsync(level, cancellationToken),
            Qt3Xq10Suite.LoadBaselines(level)
        );
        Console.WriteLine($"QT3 {LabelOf(level)}: {result.Counts}");

        await Assert.That(result.Report.IsSuccess).IsTrue();
        await Assert.That(result.Counts.Included).IsEqualTo(result.Counts.Passing + result.Counts.Baselined);
        await Assert.That(result.Counts.Excluded).IsGreaterThan(0);
    }

    [Test]
    [Arguments(XQueryVersion.V10)]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Baseline_ListsOnlyIncludedCases_EachOnceInItsOwnFile(
        XQueryVersion level,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xq10Suite.GetSelectionAsync(level, cancellationToken);
        var included = new HashSet<string>(selection.Cases.Selected.Select(c => c.Id), StringComparer.Ordinal);
        var stray = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var baselines = Qt3Xq10Suite.LoadBaselines(level);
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
        XQueryVersion level,
        Qt3Xq10Selection selection,
        IQt3Engine engine,
        IReadOnlyDictionary<string, KnownFailureBaseline> baselines
    )
    {
        var report = Qt3Xq10Run.Execute(selection, engine, baselines).Report;
        ConformanceRateReporter.Collect(
            LabelOf(level),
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
