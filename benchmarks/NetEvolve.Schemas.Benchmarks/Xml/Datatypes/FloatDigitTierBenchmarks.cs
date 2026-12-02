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
    private const string Digits19 = "Digits19";
    private const string Digits40 = "Digits40";
    private const string Digits800 = "Digits800";
    private const string Digits4096 = "Digits4096";

    private string _lexical = "";

    /// <summary>Gets or sets the digit tier: 19 digits with a wide exponent, 40, 800, and 4096 digits.</summary>
    [Params(Digits19, Digits40, Digits800, Digits4096)]
    public string Tier { get; set; } = Digits19;

    /// <summary>Prepares the lexical form and proves that both parsers accept it.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _lexical = Tier switch
        {
            Digits19 => "1.234567890123456789E-300",
            Digits40 => "1.234567890123456789012345678901234567891E-30",
            Digits800 => "1." + new string('3', 799) + "E-3",
            _ => "-" + new string('7', 4096) + "E-4100",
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
