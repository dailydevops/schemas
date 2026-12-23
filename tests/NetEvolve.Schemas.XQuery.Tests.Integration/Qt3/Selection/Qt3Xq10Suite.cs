namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Fetch;
using NetEvolve.Schemas.Conformance.Manifest;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Links;

/// <summary>The pinned QT3 suite (the same manifest as the XPath runner) with the XQuery 1.0 selection and its baselines.</summary>
internal static class Qt3Xq10Suite
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static Qt3Xq10Selection? s_selection;
    private static string? s_root;

    public static string RepositoryRoot { get; } = FindRepositoryRoot();

    public static string BaselineDirectory { get; } =
        Path.Combine(RepositoryRoot, "tests", "conformance", "baselines", "qt3-xq10");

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

    /// <summary>Gets the XQuery 1.0 selection of the fetched suite.</summary>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>The selection.</returns>
    public static async Task<Qt3Xq10Selection> GetSelectionAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return s_selection ??= Qt3Xq10Selector.Select(
                await FetchRootAsync(cancellationToken).ConfigureAwait(false)
            );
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

    /// <summary>
    /// Rewrites the baseline files with the baseline writer: one file per test set with included cases, none for any other set, each
    /// listing the cases that do not pass with the engine, and the links file of the entries.
    /// </summary>
    /// <param name="selection">The selection to record.</param>
    /// <param name="engine">The engine that decides which cases pass.</param>
    public static void RegenerateBaselines(Qt3Xq10Selection selection, IQt3Engine engine)
    {
        if (Directory.Exists(BaselineDirectory))
        {
            foreach (var file in Directory.GetFiles(BaselineDirectory, "*.txt"))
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
            BaselineFiles.Save(BaselineDirectory, testSet, ids);
        }

        Qt3Xq10Links.Write(failing);
    }

    private static SuiteManifest LoadManifest()
    {
        var path = Path.Combine(RepositoryRoot, "tests", "conformance", "suites", "qt3.json");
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
