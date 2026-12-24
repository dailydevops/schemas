namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt4;

using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Fetch;
using NetEvolve.Schemas.Conformance.Manifest;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>
/// The pinned QT4 suite: manifest, fetched catalog, selection, and baselines. The suite is fetched by checksum and never committed.
/// The catalog format is the one of QT3, so the reader, the runner, and the engine of QT3 are reused.
/// </summary>
internal static class Qt4Suite
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static Qt3Selection? s_selection;
    private static string? s_root;

    public static string BaselineDirectory { get; } =
        Path.Combine(Qt3Suite.RepositoryRoot, "tests", "conformance", "baselines", "qt4");

    public static string CountsFile { get; } =
        Path.Combine(
            Qt3Suite.RepositoryRoot,
            "tests",
            "NetEvolve.Schemas.XPath.Tests.Integration",
            "Qt4",
            "selected.txt"
        );

    public static SuiteManifest Manifest { get; } = LoadManifest();

    /// <summary>Gets the directory of the fetched suite, <c>catalog.xml</c> inside; the archive is downloaded once and cached by checksum.</summary>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>The suite directory.</returns>
    public static async Task<string> GetRootAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await FetchRootAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ = Gate.Release();
        }
    }

    /// <summary>Gets the selection of the whole suite that applies to XPath 4.0.</summary>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>The selection.</returns>
    public static async Task<Qt3Selection> GetSelectionAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (s_selection is null)
            {
                var root = await FetchRootAsync(cancellationToken).ConfigureAwait(false);
                s_selection = Qt4Selector.Select(Qt3CatalogReader.Read(root));
            }
            return s_selection;
        }
        finally
        {
            _ = Gate.Release();
        }
    }

    /// <summary>Loads the baseline of every test set that has a file, keyed by test set name.</summary>
    /// <returns>The baselines.</returns>
    public static Dictionary<string, KnownFailureBaseline> LoadBaselines()
    {
        var baselines = new Dictionary<string, KnownFailureBaseline>(StringComparer.Ordinal);
        if (Directory.Exists(BaselineDirectory))
        {
            foreach (var file in Directory.GetFiles(BaselineDirectory, "*.txt"))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                baselines.Add(name, BaselineFiles.Load(BaselineDirectory, name));
            }
        }
        return baselines;
    }

    /// <summary>Formats the number of selected cases per test set: <c>&lt;test-set&gt;&lt;tab&gt;&lt;count&gt;</c>, sorted, one line each.</summary>
    /// <param name="selection">The selection.</param>
    /// <returns>The text with <c>\n</c> line endings.</returns>
    public static string FormatCounts(Qt3Selection selection)
    {
        var names = new List<string>(selection.SelectedTestSets);
        names.Sort(StringComparer.Ordinal);
        var text = new System.Text.StringBuilder();
        foreach (var name in names)
        {
            _ = text.Append(name).Append('\t').Append(selection.SelectedIn(name).Count).Append('\n');
        }
        return text.ToString();
    }

    /// <summary>
    /// Rewrites the baseline files: one file per test set with a case that does not pass, none for any other set.
    /// </summary>
    /// <param name="selection">The selection to record.</param>
    /// <param name="engine">The engine that decides which cases pass.</param>
    public static void RegenerateBaselines(Qt3Selection selection, IQt3Engine engine)
    {
        if (Directory.Exists(BaselineDirectory))
        {
            foreach (var file in Directory.GetFiles(BaselineDirectory, "*.txt"))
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
                BaselineFiles.Save(BaselineDirectory, testSet, ids);
            }
        }
    }

    private static SuiteManifest LoadManifest()
    {
        var path = Path.Combine(Qt3Suite.RepositoryRoot, "tests", "conformance", "suites", "qt4.json");
        return SuiteManifestLoader.Parse(File.ReadAllText(path), path);
    }

    // Callers hold the gate.
    private static async Task<string> FetchRootAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (s_root is not null)
        {
            return s_root;
        }
        using var client = new HttpClient();
        var fetcher = new SuiteFetcher(new HttpSuiteTransport(client), ConformanceCache.ResolveRoot());
        return s_root = await fetcher.FetchAsync(Manifest, cancellationToken).ConfigureAwait(false);
    }
}
