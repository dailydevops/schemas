namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

using NetEvolve.Schemas.Conformance.Results;

/// <summary>The outcome of a run.</summary>
/// <param name="Report">The comparison with the baselines, the excluded cases as skipped cases.</param>
/// <param name="Counts">The counts of the run.</param>
internal sealed record Qt3Xq10Result(ConformanceReport Report, Qt3Xq10Counts Counts);
