namespace NetEvolve.Schemas.Benchmarks.Xml.Limits;

using BenchmarkDotNet.Attributes;

/// <summary>Validates a document with undeclared elements at 0.5x, 1x, and 2x of <see cref="ValidationLimits.MaxIssues"/> (#399). Every child is one issue (plus one for the root), so 1x and 2x both reach the cap and are truncated.</summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class IssueCountLimitBenchmarks
#pragma warning restore CA1515
{
    private IDtdValidator _validator = null!;
    private byte[] _half = null!;
    private byte[] _default = null!;
    private byte[] _double = null!;

    /// <summary>Builds the instances and proves the outcome of each: all issues kept at 0.5x, truncated to the limit at 1x and 2x.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var limit = ValidationLimits.Default.MaxIssues;
        _validator = DefaultLimitValidator.Create();
        _half = DefaultLimitInput.InvalidChildren(limit / 2);
        _default = DefaultLimitInput.InvalidChildren(limit);
        _double = DefaultLimitInput.InvalidChildren(limit * 2);

        var truncated = _validator.Validate(_double.AsSpan());
        if (
            DefaultLimitValidator.Issues(_validator, _half) != (limit / 2) + 1 // one issue per child plus one for the root
            || DefaultLimitValidator.Issues(_validator, _default) != limit
            || !_validator.Validate(_default.AsSpan()).IsTruncated
            || !truncated.IsTruncated
            || truncated.Issues.Count != limit
        )
        {
            throw new InvalidOperationException(
                $"The issue limit does not behave as the benchmark assumes: half {DefaultLimitValidator.Issues(_validator, _half)}, default {DefaultLimitValidator.Issues(_validator, _default)}, double {truncated.Issues.Count} (truncated {truncated.IsTruncated})."
            );
        }
    }

    /// <summary>Validates at half of the default.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateHalfIssues() => DefaultLimitValidator.Issues(_validator, _half);

    /// <summary>Validates at the default.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateDefaultIssues() => DefaultLimitValidator.Issues(_validator, _default);

    /// <summary>Validates at twice the default; the limit refuses the instance.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateDoubleIssues() => DefaultLimitValidator.Issues(_validator, _double);
}
