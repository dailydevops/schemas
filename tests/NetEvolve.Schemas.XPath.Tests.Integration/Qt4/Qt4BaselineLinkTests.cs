namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt4;

using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>Every baseline entry of the QT4 selection links a known open issue; these tests need no network and run in the default set.</summary>
public class Qt4BaselineLinkTests
{
    /// <summary>The links file: one line per baseline entry, case id, <c>#issue</c> and reason separated by tabs.</summary>
    private static readonly string LinksPath = Path.Combine(Qt4Suite.BaselineDirectory, "known-failure-links.tsv");

    /// <summary>The committed list of known open issue numbers, one per line; the guard never asks GitHub.</summary>
    private static readonly string OpenIssuesPath = Path.Combine(Qt4Suite.BaselineDirectory, "known-open-issues.lst");

    [Test]
    public async Task Baseline_EveryEntry_LinksAKnownOpenIssue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ids = Qt4Suite.LoadBaselines().Values.SelectMany(baseline => baseline.Ids).ToList();
        var links = Qt3BaselineLinkTests.ParseLinks(await File.ReadAllTextAsync(LinksPath, cancellationToken));
        var open = Qt3BaselineLinkTests.ParseIssues(await File.ReadAllTextAsync(OpenIssuesPath, cancellationToken));

        var problems = Qt3BaselineLinkTests.Verify(ids, links, open);

        await Assert.That(ids).IsNotEmpty();
        await Assert.That(problems).IsEmpty().Because(string.Join('\n', problems));
    }

    [Test]
    public async Task Baseline_Entries_AreUnique(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ids = Qt4Suite.LoadBaselines().Values.SelectMany(baseline => baseline.Ids).ToList();
        var links = Qt3BaselineLinkTests.ParseLinks(await File.ReadAllTextAsync(LinksPath, cancellationToken));

        await Assert.That(ids.Distinct(StringComparer.Ordinal).Count()).IsEqualTo(ids.Count);
        await Assert
            .That(links.Select(link => link.CaseId).Distinct(StringComparer.Ordinal).Count())
            .IsEqualTo(links.Count);
    }
}
