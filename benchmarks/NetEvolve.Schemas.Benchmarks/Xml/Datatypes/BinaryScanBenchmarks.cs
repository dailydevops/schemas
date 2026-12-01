namespace NetEvolve.Schemas.Benchmarks.Xml.Datatypes;

using System.Text;
using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Xml.Datatypes.Binary;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>Scans <c>xs:base64Binary</c> and <c>xs:hexBinary</c> forms, the validate-only path of the XSD validator.</summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class BinaryScanBenchmarks
#pragma warning restore CA1515
{
    private string _base64 = "";
    private string _wrapped = "";
    private string _hex = "";

    /// <summary>Gets or sets the input set: <c>Short</c>, <c>Typical</c>, or <c>Long</c>.</summary>
    [Params(DatatypeBenchmarkInput.Short, DatatypeBenchmarkInput.Typical, DatatypeBenchmarkInput.Long)]
    public string Size { get; set; } = DatatypeBenchmarkInput.Short;

    /// <summary>Prepares a plain, a line-wrapped, and a hexBinary form and proves that the scan accepts them.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _base64 = DatatypeBenchmarkInput.Base64(Size);
        var wrapped = new StringBuilder();
        for (var i = 0; i < _base64.Length; i += 76)
        {
            if (i > 0)
            {
                _ = wrapped.Append(' ');
            }

            _ = wrapped.Append(_base64, i, Math.Min(76, _base64.Length - i));
        }

        _wrapped = wrapped.ToString();
        _hex = Convert.ToHexString(Convert.FromBase64String(_base64));
        if (
            ScanBase64() != DatatypeError.None
            || ScanBase64Wrapped() != DatatypeError.None
            || ScanHex() != DatatypeError.None
        )
        {
            throw new InvalidOperationException("The scan rejects a benchmark form.");
        }
    }

    /// <summary>Scans a plain base64Binary form.</summary>
    /// <returns>The scan outcome.</returns>
    [Benchmark]
    public DatatypeError ScanBase64() => BinaryLexical.Scan(_base64.AsSpan(), BinaryKind.Base64Binary, out _, out _);

    /// <summary>Scans a base64Binary form with a single space between lines of 76 characters.</summary>
    /// <returns>The scan outcome.</returns>
    [Benchmark]
    public DatatypeError ScanBase64Wrapped() =>
        BinaryLexical.Scan(_wrapped.AsSpan(), BinaryKind.Base64Binary, out _, out _);

    /// <summary>Scans a hexBinary form.</summary>
    /// <returns>The scan outcome.</returns>
    [Benchmark]
    public DatatypeError ScanHex() => BinaryLexical.Scan(_hex.AsSpan(), BinaryKind.HexBinary, out _, out _);

    /// <summary>Parses a hexBinary form, scan and decode.</summary>
    /// <returns>The parse outcome.</returns>
    [Benchmark]
    public bool ParseHex() => XsdBinary.Parse(_hex.AsSpan(), BinaryKind.HexBinary).Success;
}
