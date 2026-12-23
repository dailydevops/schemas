namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>Runs the included cases against an engine and compares the result with the baselines; the excluded cases are reported as skipped.</summary>
internal static class Qt3Xq10Run
{
    /// <summary>Runs the selection.</summary>
    /// <param name="selection">The selection.</param>
    /// <param name="engine">The engine; it never sees an excluded case.</param>
    /// <param name="baselines">The known-failure baselines by test set name.</param>
    /// <returns>The report and the counts.</returns>
    public static Qt3Xq10Result Execute(
        Qt3Xq10Selection selection,
        IQt3Engine engine,
        IReadOnlyDictionary<string, KnownFailureBaseline> baselines
    )
    {
        var results = Qt3Runner.Run(selection.Cases.Selected, engine);
        var baselined = 0;
        foreach (var result in results)
        {
            if (
                result.Outcome != CaseOutcome.Pass
                && baselines.TryGetValue(result.TestSet, out var baseline)
                && baseline.Contains(result.CaseId)
            )
            {
                baselined++;
            }
        }

        var all = new List<CaseResult>(results);
        foreach (var exclusion in selection.Cases.Excluded)
        {
            all.Add(
                new CaseResult(exclusion.CaseId, TestSetOf(exclusion.CaseId), CaseOutcome.Skipped, exclusion.Reason)
            );
        }

        var report = ConformanceReport.Compare(all, baselines);
        var regressions = 0;
        var unexpected = 0;
        foreach (var set in report.TestSets)
        {
            regressions += set.Regressions.Count;
            unexpected += set.UnexpectedPasses.Count;
        }

        var counts = new Qt3Xq10Counts(
            selection.Cases.Selected.Count,
            selection.Cases.Excluded.Count,
            selection.NotApplicable,
            selection.Cases.Selected.Count - CountNotPassing(results),
            baselined,
            regressions,
            unexpected
        );
        return new Qt3Xq10Result(report, counts);
    }

    internal static string TestSetOf(string caseId) => caseId[..caseId.IndexOf('/', StringComparison.Ordinal)];

    private static int CountNotPassing(List<CaseResult> results)
    {
        var count = 0;
        foreach (var result in results)
        {
            if (result.Outcome != CaseOutcome.Pass)
            {
                count++;
            }
        }
        return count;
    }
}
