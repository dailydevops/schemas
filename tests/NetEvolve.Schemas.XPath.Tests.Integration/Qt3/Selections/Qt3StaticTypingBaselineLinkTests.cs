namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Selections;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>Every entry of the static typing baselines links a known open issue; these tests need no network and run in the default set.</summary>
public class Qt3StaticTypingBaselineLinkTests
{
    private static readonly string OpenIssuesPath = Path.Combine(
        Qt3Suite.RepositoryRoot,
        "tests",
        "conformance",
        "baselines",
        "qt3-static-typing",
        "known-open-issues.lst"
    );

    [Test]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Baseline_EveryEntry_LinksAKnownOpenIssue(
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ids = Qt3StaticTypingProfile.LoadBaselines(version).Values.SelectMany(baseline => baseline.Ids).ToList();
        var linksPath = Path.Combine(Qt3StaticTypingProfile.BaselineDirectoryOf(version), "known-failure-links.tsv");
        var links = Qt3BaselineLinkTests.ParseLinks(await File.ReadAllTextAsync(linksPath, cancellationToken));
        var open = Qt3BaselineLinkTests.ParseIssues(await File.ReadAllTextAsync(OpenIssuesPath, cancellationToken));

        var problems = Qt3BaselineLinkTests.Verify(ids, links, open);

        if (version != XPathVersion.V20) // the 2.0 tier has no remaining baseline entries
        {
            await Assert.That(ids).IsNotEmpty();
        }
        await Assert.That(problems).IsEmpty().Because(string.Join('\n', problems));
    }

    [Test]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Baseline_EveryEntry_IsAProfileCase_ThatNeedsTheFeature(
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3StaticTypingProfile.GetSelectionAsync(version, cancellationToken);
        var selected = new HashSet<string>(selection.Selected.Select(static c => c.Id), StringComparer.Ordinal);

        var stale = Qt3StaticTypingProfile
            .LoadBaselines(version)
            .Values.SelectMany(static b => b.Ids)
            .Where(id => !selected.Contains(id))
            .ToList();

        await Assert.That(stale).IsEmpty().Because(string.Join('\n', stale));
    }
}
