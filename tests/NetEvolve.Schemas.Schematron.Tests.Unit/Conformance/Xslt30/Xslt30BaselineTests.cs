namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Results;

/// <summary>The baseline writer records one file per test set with the cases that do not pass, and the run compares against it.</summary>
public class Xslt30BaselineTests
{
    private static Xslt30Case Case(string set, string name) => new() { TestSet = set, Name = name };

    private static readonly Xslt30Verdict Pass = new(true, null);
    private static readonly Xslt30Verdict Fail = new(false, "no");

    [Test]
    public async Task Write_RecordsOneSortedFilePerSet_WithOnlyTheFailingCases(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var directory = Path.Combine(Path.GetTempPath(), "xslt30-baseline-" + System.Guid.NewGuid().ToString("N"));
        try
        {
            var results = new[]
            {
                (Case("sf-b", "z"), Fail),
                (Case("sf-b", "a"), Fail),
                (Case("sf-b", "m"), Pass),
                (Case("sf-a", "ok"), Pass),
            };

            Xslt30BaselineWriter.Write(directory, results);

            await Assert
                .That(await File.ReadAllTextAsync(Path.Combine(directory, "sf-b.txt"), cancellationToken))
                .IsEqualTo("sf-b/a\nsf-b/z\n");
            await Assert
                .That(await File.ReadAllTextAsync(Path.Combine(directory, "sf-a.txt"), cancellationToken))
                .IsEqualTo(string.Empty);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Write_ReplacesTheFilesOfAnEarlierRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var directory = Path.Combine(Path.GetTempPath(), "xslt30-baseline-" + System.Guid.NewGuid().ToString("N"));
        try
        {
            _ = Directory.CreateDirectory(directory);
            await File.WriteAllTextAsync(Path.Combine(directory, "stale.txt"), "stale/x\n", cancellationToken);

            Xslt30BaselineWriter.Write(directory, [(Case("sf-a", "one"), Fail)]);

            await Assert
                .That(Directory.GetFiles(directory).Select(f => Path.GetFileName(f)).ToArray())
                .IsEquivalentTo(["sf-a.txt"]);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Compare_FailsOnARegression_AndOnAnUnexpectedPass()
    {
        var results = new[]
        {
            new CaseResult("sf-a/new-failure", "sf-a", CaseOutcome.Fail, "x"),
            new CaseResult("sf-a/fixed", "sf-a", CaseOutcome.Pass),
            new CaseResult("sf-a/known", "sf-a", CaseOutcome.Fail, "x"),
        };
        var baselines = new System.Collections.Generic.Dictionary<string, KnownFailureBaseline>
        {
            ["sf-a"] = KnownFailureBaseline.Parse("sf-a/fixed\nsf-a/known\n"),
        };

        var report = ConformanceReport.Compare(results, baselines);

        await Assert.That(report.IsSuccess).IsFalse();
        await Assert.That(report.TestSets[0].Regressions.ToArray()).IsEquivalentTo(["sf-a/new-failure"]);
        await Assert.That(report.TestSets[0].UnexpectedPasses.ToArray()).IsEquivalentTo(["sf-a/fixed"]);
    }
}
