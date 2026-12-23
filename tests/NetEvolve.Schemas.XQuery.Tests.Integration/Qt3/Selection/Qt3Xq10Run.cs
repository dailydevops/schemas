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

/// <summary>The outcome of a run.</summary>
/// <param name="Report">The comparison with the baselines, the excluded cases as skipped cases.</param>
/// <param name="Counts">The counts of the run.</param>
internal sealed record Qt3Xq10Result(ConformanceReport Report, Qt3Xq10Counts Counts);

/// <summary>The counts of a run of the XQuery 1.0 selection.</summary>
/// <param name="Included">The cases that run.</param>
/// <param name="Excluded">The cases that an entry of the exclusion list removes.</param>
/// <param name="NotApplicable">The cases that are not XQuery 1.0 cases by their spec dependency.</param>
/// <param name="Passing">The included cases that pass.</param>
/// <param name="Baselined">The included cases that do not pass and that the baseline lists.</param>
/// <param name="Regressions">The included cases that fail and that the baseline does not list.</param>
/// <param name="UnexpectedPasses">The included cases that pass and that the baseline lists.</param>
internal sealed record Qt3Xq10Counts(
    int Included,
    int Excluded,
    int NotApplicable,
    int Passing,
    int Baselined,
    int Regressions,
    int UnexpectedPasses
)
{
    /// <summary>Formats the counts for the log and the pull request.</summary>
    /// <returns>One line.</returns>
    public override string ToString() =>
        $"included {Included}, excluded {Excluded}, not applicable {NotApplicable}, passing {Passing}, baselined {Baselined}, regressions {Regressions}, unexpected passes {UnexpectedPasses}";
}
