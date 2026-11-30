namespace NetEvolve.Schemas.Conformance.Figures;

/// <summary>The counts of a run by suite label.</summary>
/// <param name="TargetFramework">The target framework leg that was counted.</param>
/// <param name="Counts">The counts by suite label.</param>
public sealed record FigureResults(string TargetFramework, IReadOnlyDictionary<string, SuiteCounts> Counts)
{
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
