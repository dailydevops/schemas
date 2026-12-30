namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Fetch;
using NetEvolve.Schemas.Conformance.Manifest;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Links;

/// <summary>The pinned QT3 suite (the same manifest as the XPath runner) for the levels 1.0, 3.0 and 3.1, the pinned QT4 suite for the level 4.0, with the XQuery selections of the language levels and their baselines.</summary>
internal static class Qt3Xq10Suite
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly Dictionary<XQueryVersion, Qt3Xq10Selection> Selections = [];
    private static readonly Dictionary<string, string> Roots = new(StringComparer.Ordinal);

    public static string RepositoryRoot { get; } = FindRepositoryRoot();

    /// <summary>Gets the baseline directory of XQuery 1.0, which also holds the links of its entries.</summary>
    public static string BaselineDirectory { get; } = BaselineDirectoryOf(XQueryVersion.V10);

    /// <summary>Gets the baseline directory of a level.</summary>
    /// <param name="level">The language level.</param>
    /// <returns>The directory.</returns>
    public static string BaselineDirectoryOf(XQueryVersion level) =>
        Path.Combine(
            RepositoryRoot,
            "tests",
            "conformance",
            "baselines",
            level switch
            {
                XQueryVersion.V40 => "qt4-xq40",
                XQueryVersion.V31 => "qt3-xq31",
                XQueryVersion.V30 => "qt3-xq30",
                _ => "qt3-xq10",
            }
        );

    public static SuiteManifest Manifest { get; } = LoadManifest("qt3");

    private static SuiteManifest Qt4Manifest { get; } = LoadManifest("qt4");

    /// <summary>Gets the manifest of the suite that a level runs: the QT4 suite for XQuery 4.0, the QT3 suite for every lower level.</summary>
    /// <param name="level">The language level.</param>
    /// <returns>The manifest.</returns>
    public static SuiteManifest ManifestOf(XQueryVersion level) => level == XQueryVersion.V40 ? Qt4Manifest : Manifest;

    /// <summary>Gets the directory of the fetched QT3 suite, <c>catalog.xml</c> inside; the archive is downloaded once and cached by checksum.</summary>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>The suite directory.</returns>
    public static Task<string> GetRootAsync(CancellationToken cancellationToken) =>
        GetRootAsync(XQueryVersion.V10, cancellationToken);

    /// <summary>Gets the directory of the fetched suite of a level, <c>catalog.xml</c> inside; the archive is downloaded once and cached by checksum.</summary>
    /// <param name="level">The language level.</param>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>The suite directory.</returns>
    public static async Task<string> GetRootAsync(XQueryVersion level, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await FetchRootAsync(level, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ = Gate.Release();
        }
    }

    /// <summary>Gets the XQuery selection of a level of the fetched suite.</summary>
    /// <param name="level">The language level.</param>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>The selection.</returns>
    public static async Task<Qt3Xq10Selection> GetSelectionAsync(
        XQueryVersion level,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!Selections.TryGetValue(level, out var selection))
            {
                selection = Qt3Xq10Selector.Select(
                    await FetchRootAsync(level, cancellationToken).ConfigureAwait(false),
                    level
                );
                Selections.Add(level, selection);
            }

            return selection;
        }
        finally
        {
            _ = Gate.Release();
        }
    }

    /// <summary>Loads the baseline of every test set that has a file, keyed by test set name.</summary>
    /// <param name="level">The language level.</param>
    /// <returns>The baselines.</returns>
    public static Dictionary<string, KnownFailureBaseline> LoadBaselines(XQueryVersion level)
    {
        var directory = BaselineDirectoryOf(level);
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

    /// <summary>
    /// Rewrites the baseline files with the baseline writer: one file per test set with included cases, none for any other set, each
    /// listing the cases that do not pass with the engine, and for XQuery 1.0 the links file of the entries.
    /// </summary>
    /// <param name="selection">The selection to record.</param>
    /// <param name="engine">The engine that decides which cases pass.</param>
    /// <param name="level">The language level of the selection.</param>
    public static void RegenerateBaselines(Qt3Xq10Selection selection, IQt3Engine engine, XQueryVersion level)
    {
        var directory = BaselineDirectoryOf(level);
        if (Directory.Exists(directory))
        {
            foreach (var file in Directory.GetFiles(directory, "*.txt"))
            {
                File.Delete(file);
            }
        }

        var failing = new List<Qt3Case>();
        foreach (var testSet in selection.Cases.SelectedTestSets)
        {
            var ids = new List<string>();
            foreach (var testCase in selection.Cases.SelectedIn(testSet))
            {
                if (Qt3Runner.Run(testCase, engine).Outcome != CaseOutcome.Pass)
                {
                    ids.Add(testCase.Id);
                    failing.Add(testCase);
                }
            }
            BaselineFiles.Save(directory, testSet, ids);
        }

        if (level == XQueryVersion.V10)
        {
            Qt3Xq10Links.Write(failing);
        }
    }

    private static SuiteManifest LoadManifest(string key)
    {
        var path = Path.Combine(RepositoryRoot, "tests", "conformance", "suites", $"{key}.json");
        return SuiteManifestLoader.Parse(File.ReadAllText(path), path);
    }

    // Callers hold the gate.
    private static async Task<string> FetchRootAsync(XQueryVersion level, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var manifest = ManifestOf(level);
        if (Roots.TryGetValue(manifest.Key, out var root))
        {
            return root;
        }
        using var client = new HttpClient();
        var fetcher = new SuiteFetcher(new HttpSuiteTransport(client), ConformanceCache.ResolveRoot());
        root = await fetcher.FetchAsync(manifest, cancellationToken).ConfigureAwait(false);
        Roots.Add(manifest.Key, root);
        return root;
    }

    private static string FindRepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Schemas.slnx")))
            {
                return dir.FullName;
            }
        }
        throw new DirectoryNotFoundException("Repository root (Schemas.slnx) not found.");
    }
}
