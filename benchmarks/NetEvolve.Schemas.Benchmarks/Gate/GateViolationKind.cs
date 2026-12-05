namespace NetEvolve.Schemas.Benchmarks.Gate;

internal enum GateViolationKind
{
    MissingMeasurement,
    MissingTarget,
    MissingBaseline,
    AllocationGrowth,
    WorseBaselineRatio,
    Regression,
    RegressionVsPrevious,
}
