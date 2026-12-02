namespace NetEvolve.Schemas.Benchmarks.Xml.Datatypes;

using System.Xml;
using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Floating;

/// <summary>Parses <c>xs:double</c> and <c>xs:float</c> forms of both digit tiers: at most 19 significant digits, and more than 19 (up to 800 kept digits plus a sticky bit).</summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class FloatDigitTierBenchmarks
#pragma warning restore CA1515
{
    private string _lexical = "";

    /// <summary>Gets or sets the input set: <c>Short</c> (19 digits, wide exponent), <c>Typical</c> (40 digits), or <c>Long</c> (800 digits).</summary>
    [Params(DatatypeBenchmarkInput.Short, DatatypeBenchmarkInput.Typical, DatatypeBenchmarkInput.Long)]
    public string Size { get; set; } = DatatypeBenchmarkInput.Short;

    /// <summary>Prepares the lexical form and proves that both parsers accept it.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _lexical = Size switch
        {
            DatatypeBenchmarkInput.Short => "1.234567890123456789E-300",
            DatatypeBenchmarkInput.Typical => "1.234567890123456789012345678901234567891E-30",
            _ => "1." + new string('3', 799) + "E-3",
        };
        if (
            !XsdFloatingPoint.ParseDouble(_lexical.AsSpan(), XsdVersion.V11).Success
            || !XsdFloatingPoint.ParseSingle(_lexical.AsSpan(), XsdVersion.V11).Success
        )
        {
            throw new InvalidOperationException($"The library rejects '{_lexical}'.");
        }

        _ = XmlConvert.ToDouble(_lexical);
    }

    /// <summary>Baseline: the <c>System.Xml</c> conversion of the same lexical form.</summary>
    /// <returns>The parsed value.</returns>
    [Benchmark(Baseline = true)]
    public double ParseDoubleSystemXml() => XmlConvert.ToDouble(_lexical);

    /// <summary>Parses the lexical form as <c>xs:double</c>.</summary>
    /// <returns>The parse outcome.</returns>
    [Benchmark]
    public bool ParseDouble() => XsdFloatingPoint.ParseDouble(_lexical.AsSpan(), XsdVersion.V11).Success;
}
