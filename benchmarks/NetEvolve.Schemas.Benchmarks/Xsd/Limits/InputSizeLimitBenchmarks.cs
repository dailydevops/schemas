namespace NetEvolve.Schemas.Benchmarks.Xsd.Limits;

using BenchmarkDotNet.Attributes;

/// <summary>
/// Validates a flat instance at 0.5x, 1x, and 2x of <see cref="ValidationLimits.MaxInputSize"/> (#399). The 2x instance
/// is refused by the limit, so its benchmark is the cost of the refusal.
/// </summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class InputSizeLimitBenchmarks
#pragma warning restore CA1515
{
    private IXsdValidator _validator = null!;
    private byte[] _half = null!;
    private byte[] _default = null!;
    private byte[] _double = null!;

    /// <summary>Builds the instances and proves the outcome of each: valid at 0.5x and 1x, refused at 2x.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var size = ValidationLimits.Default.MaxInputSize;
        _validator = LimitValidators.Create(ValidationLimits.Default);
        _half = LimitBenchmarkInput.Padded(size / 2);
        _default = LimitBenchmarkInput.Padded(size);
        _double = LimitBenchmarkInput.Padded(size * 2);

        if (
            _validator.Validate(_half.AsSpan()).Issues.Count != 0
            || _validator.Validate(_default.AsSpan()).Issues.Count != 0
            || _validator.Validate(_double.AsSpan()).Issues.Count == 0
        )
        {
            throw new InvalidOperationException("The input size limit does not behave as the benchmark assumes.");
        }
    }

    /// <summary>Validates at half of the default input size.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateHalfSize() => _validator.Validate(_half.AsSpan()).Issues.Count;

    /// <summary>Validates at the default input size.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateDefaultSize() => _validator.Validate(_default.AsSpan()).Issues.Count;

    /// <summary>Validates at twice the default input size; the limit refuses the instance.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateDoubleSize() => _validator.Validate(_double.AsSpan()).Issues.Count;
}
