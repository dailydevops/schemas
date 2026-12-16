namespace NetEvolve.Schemas.Benchmarks.Xml.Datatypes;

using System.Xml;
using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Xml.Datatypes.Floating;

/// <summary>Formats <c>xs:double</c> values to the canonical form; the integral cases take the integer shortcut.</summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class DoubleFormatBenchmarks
#pragma warning restore CA1515
{
    private double _value;

    /// <summary>Gets or sets the input set: <c>Short</c> (1), <c>Typical</c> (1234), or <c>Long</c> (3.14159).</summary>
    [Params(DatatypeBenchmarkInput.Short, DatatypeBenchmarkInput.Typical, DatatypeBenchmarkInput.Long)]
    public string Size { get; set; } = DatatypeBenchmarkInput.Short;

    /// <summary>Selects the value for the input set.</summary>
    [GlobalSetup]
    public void Setup() =>
        _value = Size switch
        {
            DatatypeBenchmarkInput.Short => 1d,
            DatatypeBenchmarkInput.Typical => 1234d,
            _ => 3.14159d,
        };

    /// <summary>Baseline: the <c>System.Xml</c> conversion of the same value (shortest round-trip form, not the XSD canonical form).</summary>
    /// <returns>The lexical form.</returns>
    [Benchmark(Baseline = true)]
    public string ToCanonicalStringSystemXml() => XmlConvert.ToString(_value);

    /// <summary>Formats the value to the canonical string.</summary>
    /// <returns>The canonical string.</returns>
    [Benchmark]
    public string ToCanonicalString() => XsdFloatingPoint.ToCanonicalString(_value);
}
