namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Selections;

using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>
/// The QT3 static typing profile: the cases that carry the dependency <c>feature staticTyping</c>, selected for the XPath 2.0, 3.0, and
/// 3.1 selections with the dependency met, and run with the static typing option on. Every version has its own baseline directory,
/// <c>tests/conformance/baselines/qt3-static-typing/xp20</c>, <c>xp30</c>, and <c>xp31</c>, one file per test set, because a case that
/// several selections share is run under each version.
/// </summary>
internal static class Qt3StaticTypingProfile
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly Dictionary<XPathVersion, Qt3Selection> Selections = [];
    private static IReadOnlyList<Qt3TestSet>? s_testSets;

    /// <summary>Gets the versions of the profile.</summary>
    public static IReadOnlyList<XPathVersion> Versions { get; } =
    [XPathVersion.V20, XPathVersion.V30, XPathVersion.V31];

    public static string BaselineDirectoryOf(XPathVersion version) =>
        Path.Combine(
            Qt3Suite.RepositoryRoot,
            "tests",
            "conformance",
            "baselines",
            "qt3-static-typing",
            version switch
            {
                XPathVersion.V20 => "xp20",
                XPathVersion.V30 => "xp30",
                XPathVersion.V31 => "xp31",
                _ => throw new ArgumentOutOfRangeException(nameof(version), version, null),
            }
        );

    /// <summary>Selects the profile cases of a version.</summary>
    /// <param name="testSets">The test sets of the catalog.</param>
    /// <param name="version">The version.</param>
    /// <returns>The selection: only the cases that carry <c>feature staticTyping</c> and meet every other dependency.</returns>
    public static Qt3Selection Select(IReadOnlyList<Qt3TestSet> testSets, XPathVersion version) =>
        version switch
        {
            XPathVersion.V20 => Qt3Selector.Select(testSets, staticTyping: true),
            XPathVersion.V30 => Qt3Xp3Selector.Select(testSets, Qt3SpecLevel.XPath30, staticTyping: true),
            XPathVersion.V31 => Qt3Xp3Selector.Select(testSets, Qt3SpecLevel.XPath31, staticTyping: true),
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, null),
        };

    /// <summary>Gets the profile selection of a version.</summary>
    /// <param name="version">The version.</param>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>The selection.</returns>
    public static async Task<Qt3Selection> GetSelectionAsync(XPathVersion version, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var root = await Qt3Suite.GetRootAsync(cancellationToken).ConfigureAwait(false);
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            s_testSets ??= Qt3CatalogReader.Read(root);
            if (!Selections.TryGetValue(version, out var selection))
            {
                Selections.Add(version, selection = Select(s_testSets, version));
            }
            return selection;
        }
        finally
        {
            _ = Gate.Release();
        }
    }

    /// <summary>Loads the baseline of every test set that has a file for the version, keyed by test set name.</summary>
    /// <param name="version">The version.</param>
    /// <returns>The baselines.</returns>
    public static Dictionary<string, KnownFailureBaseline> LoadBaselines(XPathVersion version)
    {
        var directory = BaselineDirectoryOf(version);
        var baselines = new Dictionary<string, KnownFailureBaseline>(StringComparer.Ordinal);
        if (Directory.Exists(directory))
        {
            foreach (var file in Directory.GetFiles(directory, "*.txt"))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                baselines.Add(name, BaselineFiles.Load(directory, name));
            }
        }
        return baselines;
    }

    /// <summary>Rewrites the baseline files of one version: one file per test set that has a case that does not pass.</summary>
    /// <param name="version">The version.</param>
    /// <param name="selection">The selection to record.</param>
    /// <param name="engine">The engine that decides which cases pass.</param>
    public static void RegenerateBaselines(XPathVersion version, Qt3Selection selection, IQt3Engine engine)
    {
        var directory = BaselineDirectoryOf(version);
        if (Directory.Exists(directory))
        {
            foreach (var file in Directory.GetFiles(directory, "*.txt"))
            {
                File.Delete(file);
            }
        }
        foreach (var testSet in selection.SelectedTestSets)
        {
            var ids = new List<string>();
            foreach (var testCase in selection.SelectedIn(testSet))
            {
                if (Qt3Runner.Run(testCase, engine).Outcome != CaseOutcome.Pass)
                {
                    ids.Add(testCase.Id);
                }
            }
            if (ids.Count > 0)
            {
                BaselineFiles.Save(directory, testSet, ids);
            }
        }
    }
}
