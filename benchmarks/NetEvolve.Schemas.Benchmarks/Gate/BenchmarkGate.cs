namespace NetEvolve.Schemas.Benchmarks.Gate;

/// <summary>Compares results with recorded targets and the <c>System.Xml</c> baseline.</summary>
internal static class BenchmarkGate
{
    /// <summary>Allowed slowdown against the recorded mean when no baseline exists.</summary>
    public const double AllowedRegression = 0.05;

    /// <summary>
    /// Factor applied to a recorded <c>baselineRatio</c> before it fails: the measured ratio may be up to 15 % above
    /// the target, which absorbs the noise of shared CI runners. Allocations stay at zero tolerance.
    /// </summary>
    public const double RatioTolerance = 1.15;

    /// <summary>
    /// Allowed slowdown against the same benchmark measured on the previous commit in the same job. Both runs share
    /// one runner, so the ratio is independent of the CPU the runner drew.
    /// </summary>
    public const double AllowedRegressionVsBase = 0.05;

    /// <summary>
    /// Gates <paramref name="results"/>. Allocations are always checked against the targets. Speed is checked against
    /// <paramref name="previous"/> (the same benchmarks measured on the previous commit on the same runner) when it
    /// is given; a benchmark without a previous measurement (new benchmark) is not speed-gated. Without
    /// <paramref name="previous"/> the recorded absolute targets decide (local use).
    /// </summary>
    public static IReadOnlyList<GateViolation> Evaluate(
        IReadOnlyList<BenchmarkResult> results,
        IReadOnlyList<BenchmarkTarget> targets,
        IReadOnlyList<BenchmarkResult>? previous = null
    )
    {
        var prev = new Dictionary<string, BenchmarkResult>(StringComparer.Ordinal);
        foreach (var r in previous ?? [])
        {
            if (!double.IsNaN(r.MeanNs))
            {
                prev[r.Name] = r;
            }
        }

        var byName = new Dictionary<string, BenchmarkTarget>(StringComparer.Ordinal);
        foreach (var t in targets)
        {
            byName[t.Name] = t;
        }

        var baselines = new Dictionary<string, BenchmarkResult>(StringComparer.Ordinal);
        foreach (var r in results)
        {
            if (r.IsBaseline)
            {
                baselines[r.Group] = r;
            }
        }

        var violations = new List<GateViolation>();
        foreach (var r in results)
        {
            if (double.IsNaN(r.MeanNs))
            {
                violations.Add(
                    new(
                        r.Name,
                        GateViolationKind.MissingMeasurement,
                        $"no measurement for {r.Name}: the benchmark did not run or failed to build"
                    )
                );
                continue;
            }

            if (r.IsBaseline)
            {
                continue; // The baseline is the reference, not a gated benchmark.
            }

            if (!byName.TryGetValue(r.Name, out var t))
            {
                violations.Add(new(r.Name, GateViolationKind.MissingTarget, "no recorded target"));
                continue;
            }

            Check(r, t, baselines, previous is null ? null : prev, violations);
        }
        return violations;
    }

    private static void Check(
        BenchmarkResult r,
        BenchmarkTarget t,
        Dictionary<string, BenchmarkResult> baselines,
        Dictionary<string, BenchmarkResult>? prev,
        List<GateViolation> violations
    )
    {
        if (r.AllocatedBytes > t.AllocatedBytes)
        {
            violations.Add(
                new(
                    r.Name,
                    GateViolationKind.AllocationGrowth,
                    $"allocated {r.AllocatedBytes} B > target {t.AllocatedBytes} B"
                )
            );
        }

        if (prev is not null)
        {
            if (prev.TryGetValue(r.Name, out var p) && r.MeanNs > p.MeanNs * (1 + AllowedRegressionVsBase))
            {
                violations.Add(
                    new(
                        r.Name,
                        GateViolationKind.RegressionVsPrevious,
                        FormattableString.Invariant(
                            $"mean {r.MeanNs:F1} ns > previous commit {p.MeanNs:F1} ns + 5 % (ratio {r.MeanNs / p.MeanNs:F3})"
                        )
                    )
                );
            }
        }
        else if (t.BaselineRatio is { } targetRatio)
        {
            if (!baselines.TryGetValue(r.Group, out var baseline))
            {
                violations.Add(
                    new(r.Name, GateViolationKind.MissingBaseline, "target has a baseline ratio but no baseline result")
                );
            }
            else
            {
                var ratio = r.MeanNs / baseline.MeanNs;
                var limit = targetRatio * RatioTolerance;
                if (ratio > limit)
                {
                    violations.Add(
                        new(
                            r.Name,
                            GateViolationKind.WorseBaselineRatio,
                            FormattableString.Invariant(
                                $"ratio {ratio:F3} > target {targetRatio:F3} (limit {limit:F3})"
                            )
                        )
                    );
                }
            }
        }
        else if (r.MeanNs > t.MeanNs * (1 + AllowedRegression))
        {
            violations.Add(
                new(r.Name, GateViolationKind.Regression, $"mean {r.MeanNs:F1} ns > target {t.MeanNs:F1} ns + 5 %")
            );
        }
    }

    /// <summary>Gates one report against all <c>*.json</c> files of a targets directory. Returns 0 on success, 1 on violations.</summary>
    public static int Run(
        string resultsPath,
        string targetsDirectory,
        TextWriter output,
        string? previousReportPath = null
    )
    {
        var results = Path.GetFullPath(resultsPath);
        var targets = new List<BenchmarkTarget>();
        foreach (var file in Directory.GetFiles(targetsDirectory, "*.json"))
        {
            if (!string.Equals(Path.GetFullPath(file), results, StringComparison.OrdinalIgnoreCase))
            {
                targets.AddRange(TargetReader.Read(File.ReadAllText(file)));
            }
        }

        // A missing previous report (the previous commit did not build or ran no such class) skips the speed check.
        IReadOnlyList<BenchmarkResult>? previous = null;
        if (previousReportPath is not null && File.Exists(previousReportPath))
        {
            previous = ResultReader.Read(File.ReadAllText(previousReportPath), allowMissingMeasurement: true);
        }
        else if (previousReportPath is not null)
        {
            output.WriteLine($"No previous-commit report at {previousReportPath}; speed is not gated for this report.");
            previous = [];
        }

        var violations = Evaluate(
            ResultReader.Read(File.ReadAllText(results), allowMissingMeasurement: true),
            targets,
            previous
        );
        foreach (var v in violations)
        {
            output.WriteLine($"{v.Kind}: {v.Name}: {v.Message}");
        }
        return violations.Count == 0 ? 0 : 1;
    }
}
