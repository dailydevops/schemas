namespace NetEvolve.Schemas.Benchmarks.Xml.Datatypes;

using System.Xml;
using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Floating;

/// <summary>Parses <c>xs:float</c> and 17-digit <c>xs:double</c> forms that reach the 128-bit scaling of the rounding path.</summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class FloatScaleBenchmarks
#pragma warning restore CA1515
{
    private string _float = "";
    private string _double = "";

    /// <summary>Gets or sets the input set: <c>Short</c>, <c>Typical</c>, or <c>Long</c>.</summary>
    [Params(DatatypeBenchmarkInput.Short, DatatypeBenchmarkInput.Typical, DatatypeBenchmarkInput.Long)]
    public string Size { get; set; } = DatatypeBenchmarkInput.Short;

    /// <summary>Prepares the lexical forms and proves that both parsers accept them.</summary>
    [GlobalSetup]
    public void Setup()
    {
        (_float, _double) = Size switch
        {
            DatatypeBenchmarkInput.Short => ("1.5", "0.30000000000000004"),
            DatatypeBenchmarkInput.Typical => ("3.14159", "0.17976931348623157"),
            _ => ("3.4028235E-5", "12345678901234567E-17"),
        };
        if (
            !XsdFloatingPoint.ParseSingle(_float.AsSpan(), XsdVersion.V11).Success
            || !XsdFloatingPoint.ParseDouble(_double.AsSpan(), XsdVersion.V11).Success
        )
        {
            throw new InvalidOperationException($"The library rejects '{_float}' or '{_double}'.");
        }

        _ = XmlConvert.ToSingle(_float);
        _ = XmlConvert.ToDouble(_double);
    }

    /// <summary>Baseline: the <c>System.Xml</c> conversion of an <c>xs:float</c> form.</summary>
    /// <returns>The parsed value.</returns>
    [Benchmark(Baseline = true)]
    public float ParseSingleSystemXml() => XmlConvert.ToSingle(_float);

    /// <summary>Parses an <c>xs:float</c> form.</summary>
    /// <returns>The parse outcome.</returns>
    [Benchmark]
    public bool ParseSingle() => XsdFloatingPoint.ParseSingle(_float.AsSpan(), XsdVersion.V11).Success;

    /// <summary>Parses a 17-digit <c>xs:double</c> form.</summary>
    /// <returns>The parse outcome.</returns>
    [Benchmark]
    public bool ParseDouble17Digits() => XsdFloatingPoint.ParseDouble(_double.AsSpan(), XsdVersion.V11).Success;
}
