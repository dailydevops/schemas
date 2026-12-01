namespace NetEvolve.Schemas.Conformance.Figures;

/// <summary>The counts of a run by suite label.</summary>
/// <param name="TargetFramework">The target framework leg that was counted.</param>
/// <param name="Counts">The counts by suite label.</param>
/// <param name="TestSets">The counts by suite label and test set, or <see langword="null"/> when they were not collected.</param>
public sealed record FigureResults(
    string TargetFramework,
    IReadOnlyDictionary<string, SuiteCounts> Counts,
    IReadOnlyDictionary<(string Suite, string TestSet), SuiteCounts>? TestSets = null
)
{
    /// <summary>Gets the counts of the test sets of a suite.</summary>
    /// <param name="suite">The suite label.</param>
    /// <returns>The test sets of the suite with their counts, in no particular order.</returns>
    public IEnumerable<(string TestSet, SuiteCounts Counts)> CountsOfTestSets(string suite) =>
        (TestSets ?? new Dictionary<(string Suite, string TestSet), SuiteCounts>())
            .Where(e => string.Equals(e.Key.Suite, suite, StringComparison.Ordinal))
            .Select(e => (e.Key.TestSet, e.Value));

    /// <summary>Gets the counts of a suite.</summary>
    /// <param name="suite">The suite label.</param>
    /// <returns>The counts.</returns>
    /// <exception cref="InvalidOperationException">The report has no case of the suite.</exception>
    public SuiteCounts Get(string suite) =>
        Counts.TryGetValue(suite, out var value)
            ? value
            : throw new InvalidOperationException(
                $"The report of '{TargetFramework}' has no case of the suite '{suite}'."
            );
}
