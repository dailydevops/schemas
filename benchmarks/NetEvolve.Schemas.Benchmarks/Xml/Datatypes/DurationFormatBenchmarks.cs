namespace NetEvolve.Schemas.Benchmarks.Xml.Datatypes;

using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Xml.Datatypes.Duration;

/// <summary>Formats <c>xs:duration</c> values to the canonical lexical form.</summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class DurationFormatBenchmarks
#pragma warning restore CA1515
{
    private XsdDuration _value;

    /// <summary>Gets or sets the input set: <c>Short</c>, <c>Typical</c>, or <c>Long</c>.</summary>
    [Params(DatatypeBenchmarkInput.Short, DatatypeBenchmarkInput.Typical, DatatypeBenchmarkInput.Long)]
    public string Size { get; set; } = DatatypeBenchmarkInput.Short;

    /// <summary>Parses the lexical form of the input set.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var result = XsdDuration.Parse(DatatypeBenchmarkInput.Duration(Size).AsSpan());
        if (!result.Success)
        {
            throw new InvalidOperationException("The library rejects the input.");
        }

        _value = result.Value;
    }

    /// <summary>Formats the value to the canonical string.</summary>
    /// <returns>The canonical string.</returns>
    [Benchmark]
    public string ToStringDuration() => _value.ToString();
}
