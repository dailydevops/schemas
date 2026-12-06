namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Selections;

/// <summary>Every baseline entry of the XPath 3.0 and 3.1 tiers links a known open bug issue; these tests need no network.</summary>
public class Qt3Xp3BaselineLinkTests
{
    [Test]
    [Arguments(Qt3SpecLevel.XPath30)]
    [Arguments(Qt3SpecLevel.XPath31)]
    public async Task Baseline_EveryEntry_LinksAKnownOpenIssue(Qt3SpecLevel level, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var directory = Qt3Xp3Selections.BaselineDirectoryOf(level);
        var baselines = Qt3Xp3Selections.LoadBaselines(level);
        var ids = baselines.Values.SelectMany(baseline => baseline.Ids).ToList();
        var links = Qt3BaselineLinkTests.ParseLinks(
            await File.ReadAllTextAsync(Path.Combine(directory, "known-failure-links.tsv"), cancellationToken)
        );
        var open = Qt3BaselineLinkTests.ParseIssues(
            await File.ReadAllTextAsync(Path.Combine(directory, "known-open-issues.lst"), cancellationToken)
        );

        var problems = Qt3BaselineLinkTests.Verify(ids, links, open);

        // A fully passing tier has no entries left, so assert the baseline files load instead of the ids.
        await Assert.That(baselines).IsNotEmpty();
        await Assert.That(problems).IsEmpty().Because(string.Join('\n', problems));
    }
}
