namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Fetch;
using NetEvolve.Schemas.Conformance.Manifest;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.Schematron.Tests.Unit.SuitePins;

/// <summary>The pinned W3C XSLT 3.0 suite (fetched once by checksum), its streaming selection, its baselines, and the run.</summary>
internal static class Xslt30Suite
{
    private static readonly TimeSpan CaseTimeout = TimeSpan.FromSeconds(60);
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static string? s_root;
    private static Xslt30Selection? s_selection;

    public static string BaselineDirectory { get; } =
        Path.Combine(SuitePinFiles.RepositoryRoot, "tests", "conformance", "baselines", "xslt30-streaming");

    public static async Task<string> GetRootAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (s_root is null)
            {
                using var client = new HttpClient();
                var fetcher = new SuiteFetcher(new HttpSuiteTransport(client), ConformanceCache.ResolveRoot());
                s_root = await fetcher
                    .FetchAsync(SuitePinFiles.Load("xslt30-test.json"), cancellationToken)
                    .ConfigureAwait(false);
            }

            return s_root;
        }
        finally
        {
            _ = Gate.Release();
        }
    }

    public static async Task<Xslt30Selection> GetSelectionAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var root = await GetRootAsync(cancellationToken).ConfigureAwait(false);
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return s_selection ??= Xslt30Selector.Select(root);
        }
        finally
        {
            _ = Gate.Release();
        }
    }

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

    /// <summary>Runs a case with a time limit and judges it.</summary>
    public static Xslt30Verdict Run(Xslt30Case testCase, string root, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(CaseTimeout);
        var observation = Xslt30Engine.Run(testCase, root, limit.Token);
        return testCase.Expectation is null
            ? new Xslt30Verdict(false, "The case has no result element.")
            : Xslt30Judge.Judge(testCase.Expectation, observation);
    }

    public static IEnumerable<CaseResult> RunAll(
        IEnumerable<Xslt30Case> cases,
        string root,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var testCase in cases)
        {
            var verdict = Run(testCase, root, cancellationToken);
            yield return new CaseResult(
                testCase.Id,
                testCase.TestSet,
                verdict.Passed ? CaseOutcome.Pass : CaseOutcome.Fail,
                verdict.Reason
            );
        }
    }
}
