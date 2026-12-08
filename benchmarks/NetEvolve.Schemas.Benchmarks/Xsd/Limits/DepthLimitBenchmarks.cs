namespace NetEvolve.Schemas.Benchmarks.Xsd.Limits;

using BenchmarkDotNet.Attributes;

/// <summary>
/// Validates a nested instance at 0.5x, 1x, and 2x of <see cref="ValidationLimits.MaxDepth"/> (#399). The 2x instance is
/// refused by the limit, so its benchmark is the cost of the refusal. The last benchmark runs the default depth on a
/// thread with the 1 MB stack ceiling of the design; a stack overflow would end the run.
/// </summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class DepthLimitBenchmarks
#pragma warning restore CA1515
{
    private const int StackCeilingBytes = 1024 * 1024;

    private IXsdValidator _validator = null!;
    private byte[] _half = null!;
    private byte[] _default = null!;
    private byte[] _double = null!;

    /// <summary>Builds the instances and proves the outcome of each: valid at 0.5x and 1x, refused at 2x.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var depth = ValidationLimits.Default.MaxDepth;
        _validator = LimitValidators.Create(ValidationLimits.Default);
        _half = LimitBenchmarkInput.Nested(depth / 2);
        _default = LimitBenchmarkInput.Nested(depth);
        _double = LimitBenchmarkInput.Nested(depth * 2);

        if (
            LimitValidators.ValidateOnStack(_validator, _half, StackCeilingBytes) != 0
            || LimitValidators.ValidateOnStack(_validator, _default, StackCeilingBytes) != 0
            || LimitValidators.ValidateOnStack(_validator, _double, StackCeilingBytes) == 0
        )
        {
            throw new InvalidOperationException("The depth limit does not behave as the benchmark assumes.");
        }
    }

    /// <summary>Validates at half of the default depth.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateHalfDepth() => _validator.Validate(_half.AsSpan()).Issues.Count;

    /// <summary>Validates at the default depth.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateDefaultDepth() => _validator.Validate(_default.AsSpan()).Issues.Count;

    /// <summary>Validates at twice the default depth; the limit refuses the instance.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateDoubleDepth() => _validator.Validate(_double.AsSpan()).Issues.Count;

    /// <summary>Validates at the default depth on a thread with a 1 MB stack.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateDefaultDepthOnOneMegabyteStack() =>
        LimitValidators.ValidateOnStack(_validator, _default, StackCeilingBytes);
}
