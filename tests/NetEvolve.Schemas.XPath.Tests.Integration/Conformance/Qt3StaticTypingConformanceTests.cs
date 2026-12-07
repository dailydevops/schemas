namespace NetEvolve.Schemas.XPath.Tests.Integration.Conformance;

using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Reporting;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Selections;

/// <summary>
/// The QT3 static typing profile: the cases with the dependency <c>feature staticTyping</c> run with the option on against the baselines of
/// <c>tests/conformance/baselines/qt3-static-typing</c>, and the whole XPath 2.0 selection runs once with the option on to prove that the
/// feature rejects no valid expression.
/// </summary>
public class Qt3StaticTypingConformanceTests
{
    public static IEnumerable<Func<(XPathVersion, string)>> TestSets()
    {
        foreach (var version in Qt3StaticTypingProfile.Versions)
        {
            foreach (
                var name in Qt3StaticTypingProfile
                    .LoadBaselines(version)
                    .Keys.OrderBy(name => name, StringComparer.Ordinal)
            )
            {
                yield return () => (version, name);
            }
        }
    }

    [Test]
    [Explicit]
    [Category(ConformanceCategory.Name)]
    [MethodDataSource(nameof(TestSets))]
    public async Task TestSet_MatchesBaseline(XPathVersion version, string testSet, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3StaticTypingProfile.GetSelectionAsync(version, cancellationToken);
        var engine = await Qt3Engine.GetSharedAsync(cancellationToken, version, staticTyping: true);
        var results = Qt3Runner.Run(selection.SelectedIn(testSet), engine);
        var baselines = new Dictionary<string, KnownFailureBaseline>(StringComparer.Ordinal)
        {
            [testSet] = Qt3StaticTypingProfile.LoadBaselines(version)[testSet],
        };

        var report = ConformanceReport.Compare(results, baselines);

        await Assert
            .That(report.IsSuccess)
            .IsTrue()
            .Because(report.IsSuccess ? string.Empty : Qt3FailureMessage.Format(report.TestSets[0]));
    }

    /// <summary>Every profile case of a version is either passing or a baseline entry, and the baseline files list no other case.</summary>
    [Test]
    [Explicit]
    [Category(ConformanceCategory.Name)]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Profile_EveryCase_IsPassingOrABaselineEntry(
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3StaticTypingProfile.GetSelectionAsync(version, cancellationToken);
        var engine = await Qt3Engine.GetSharedAsync(cancellationToken, version, staticTyping: true);
        var baselines = Qt3StaticTypingProfile.LoadBaselines(version);
        var report = ConformanceReport.Compare(Qt3Runner.Run(selection.Selected, engine), baselines);

        await Assert.That(selection.Selected).IsNotEmpty();
        await Assert.That(report.IsSuccess).IsTrue();
        await Assert.That(report.Counts.Failed + report.Counts.Skipped).IsEqualTo(baselines.Values.Sum(b => b.Count));
    }

    /// <summary>
    /// The regression guard: a case of the whole XPath 2.0 selection that passes with the option off must pass with the option on,
    /// because the feature must not reject a valid expression.
    /// </summary>
    [Test]
    [Explicit]
    [Category(ConformanceCategory.Name)]
    public async Task Xp20Selection_PassingWithTheOptionOff_StillPassesWithTheOptionOn(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Suite.GetSelectionAsync(cancellationToken);
        var off = await Qt3Engine.GetSharedAsync(cancellationToken);
        var on = await Qt3Engine.GetSharedAsync(cancellationToken, XPathVersion.V20, staticTyping: true);

        var regressions = Regressions(selection.Selected, off, on);

        await Assert.That(selection.Selected).IsNotEmpty();
        await Assert.That(regressions).IsEmpty().Because(string.Join(Environment.NewLine, regressions));
    }

    /// <summary>Finds the cases that pass on the reference engine and do not pass on the engine under test.</summary>
    /// <param name="cases">The cases.</param>
    /// <param name="off">The reference engine.</param>
    /// <param name="on">The engine under test.</param>
    /// <returns>The ids of the regressions with the reason, in case order.</returns>
    internal static List<string> Regressions(IEnumerable<Qt3Case> cases, IQt3Engine off, IQt3Engine on)
    {
        var regressions = new List<string>();
        foreach (var testCase in cases)
        {
            if (Qt3Runner.Run(testCase, off).Outcome == CaseOutcome.Pass)
            {
                var result = Qt3Runner.Run(testCase, on);
                if (result.Outcome != CaseOutcome.Pass)
                {
                    regressions.Add($"{testCase.Id}: {result.Reason}");
                }
            }
        }
        return regressions;
    }

    /// <summary>Rewrites the baseline files of the profile; run it with the explicit filter after a deliberate change.</summary>
    [Test]
    [Explicit]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Baseline_Regenerate(XPathVersion version, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3StaticTypingProfile.GetSelectionAsync(version, cancellationToken);

        Qt3StaticTypingProfile.RegenerateBaselines(
            version,
            selection,
            await Qt3Engine.GetSharedAsync(cancellationToken, version, staticTyping: true)
        );

        await Assert.That(selection.Selected).IsNotEmpty();
    }
}
