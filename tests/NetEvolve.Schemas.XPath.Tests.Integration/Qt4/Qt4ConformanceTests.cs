namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt4;

using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Reporting;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>
/// Runs the QT4 selection (the whole pinned suite, filtered by the spec dependency) against the known-failure baselines of
/// <c>tests/conformance/baselines/qt4</c>, one test per test set. The conformance workflow selects the tests by their category. Every query is compiled under <see cref="XPathVersion.V40"/>. A failure
/// that is not in the baseline and a baselined case that passes both fail the run, so a case cannot leave or enter the baseline
/// without a change to the file.
/// </summary>
public class Qt4ConformanceTests
{
    /// <summary>The label of the job summary item, one per target framework.</summary>
    internal const string SuiteLabel = "NetEvolve.Schemas.XPath XPath 4.0 QT4 selection";

    public static IEnumerable<Func<string>> TestSets()
    {
        // One test per test set that has at least one selected case, so a set whose cases all pass is run too.
        foreach (var name in ReadCounts().Keys.OrderBy(name => name, StringComparer.Ordinal))
        {
            yield return () => name;
        }
    }

    [Test]
    [Explicit]
    [Category(ConformanceCategory.Name)]
    [MethodDataSource(nameof(TestSets))]
    public async Task TestSet_MatchesBaseline(string testSet, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt4Suite.GetSelectionAsync(cancellationToken);
        var engine = await EngineAsync(cancellationToken);
        var results = Qt3Runner.Run(selection.SelectedIn(testSet), engine);
        var baselines = new Dictionary<string, KnownFailureBaseline>(StringComparer.Ordinal)
        {
            [testSet] = BaselineFiles.Load(Qt4Suite.BaselineDirectory, testSet),
        };

        var report = ConformanceReport.Compare(results, baselines);

        ConformanceRateReporter.Collect(
            SuiteLabel,
            TargetFrameworkName.Of(typeof(Qt4ConformanceTests).Assembly),
            report
        );

        await Assert
            .That(report.IsSuccess)
            .IsTrue()
            .Because(report.IsSuccess ? string.Empty : Qt3FailureMessage.Format(report.TestSets[0]));
    }

    /// <summary>Rewrites the baseline files; run it with the explicit filter after a deliberate change or a re-pin of the suite.</summary>
    [Test]
    [Explicit]
    public async Task Baseline_Regenerate(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt4Suite.GetSelectionAsync(cancellationToken);

        Qt4Suite.RegenerateBaselines(selection, await EngineAsync(cancellationToken));
        await File.WriteAllTextAsync(Qt4Suite.CountsFile, Qt4Suite.FormatCounts(selection), cancellationToken);

        await Assert.That(File.Exists(Qt4Suite.CountsFile)).IsTrue();
    }

    internal static Dictionary<string, int> ReadCounts()
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var line in File.ReadLines(Qt4Suite.CountsFile))
        {
            var parts = line.Split('\t');
            if (parts.Length == 2)
            {
                counts.Add(parts[0], int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
            }
        }
        return counts;
    }

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static Qt3Engine? s_engine;

    private static async Task<Qt3Engine> EngineAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return s_engine ??= new Qt3Engine(
                await Qt4Suite.GetRootAsync(cancellationToken).ConfigureAwait(false),
                XPathVersion.V40
            );
        }
        finally
        {
            _ = Gate.Release();
        }
    }
}
