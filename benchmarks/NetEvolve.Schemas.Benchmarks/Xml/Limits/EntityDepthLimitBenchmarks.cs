namespace NetEvolve.Schemas.Benchmarks.Xml.Limits;

using BenchmarkDotNet.Attributes;

/// <summary>Validates a chain of nested entity references at 0.5x, 1x, and 2x of <see cref="ValidationLimits.MaxEntityDepth"/> (#399). The 2x instance is refused by the limit, so its benchmark is the cost of the refusal.</summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class EntityDepthLimitBenchmarks
#pragma warning restore CA1515
{
    private IDtdValidator _validator = null!;
    private byte[] _half = null!;
    private byte[] _default = null!;
    private byte[] _double = null!;

    /// <summary>Builds the instances and proves the outcome of each: valid at 0.5x and 1x, refused at 2x.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var limit = ValidationLimits.Default.MaxEntityDepth;
        _validator = DefaultLimitValidator.Create();
        _half = DefaultLimitInput.EntityChain(limit / 2);
        _default = DefaultLimitInput.EntityChain(limit);
        _double = DefaultLimitInput.EntityChain(limit * 2);
        DefaultLimitValidator.Prove(_validator, _half, _default, _double, "MaxEntityDepth");
    }

    /// <summary>Validates at half of the default.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateHalfEntityDepth() => DefaultLimitValidator.Issues(_validator, _half);

    /// <summary>Validates at the default.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateDefaultEntityDepth() => DefaultLimitValidator.Issues(_validator, _default);

    /// <summary>Validates at twice the default; the limit refuses the instance.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateDoubleEntityDepth() => DefaultLimitValidator.Issues(_validator, _double);
}
