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
    private readonly string _float = "3.4028235E-5";
    private readonly string _double = "0.30000000000000004";

    /// <summary>Baseline: the <c>System.Xml</c> conversion of an <c>xs:float</c> form.</summary>
    /// <returns>The parsed value.</returns>
    [Benchmark(Baseline = true)]
    public float ParseSingleSystemXml() => XmlConvert.ToSingle(_float);

    /// <summary>Parses an <c>xs:float</c> form with a negative exponent.</summary>
    /// <returns>The parse outcome.</returns>
    [Benchmark]
    public bool ParseSingle() => XsdFloatingPoint.ParseSingle(_float.AsSpan(), XsdVersion.V11).Success;

    /// <summary>Parses a 17-digit <c>xs:double</c> form.</summary>
    /// <returns>The parse outcome.</returns>
    [Benchmark]
    public bool ParseDouble17Digits() => XsdFloatingPoint.ParseDouble(_double.AsSpan(), XsdVersion.V11).Success;
}
