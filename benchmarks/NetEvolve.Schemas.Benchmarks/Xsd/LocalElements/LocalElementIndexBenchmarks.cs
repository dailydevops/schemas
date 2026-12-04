namespace NetEvolve.Schemas.Benchmarks.Xsd.LocalElements;

using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// Builds the local element index of a complex type (see <c>LocalElementTypes.Collect</c>) with one hash lookup per name
/// (<c>TryAdd</c>, not available on netstandard2.0) versus two (<c>ContainsKey</c> plus indexer). Every tenth name repeats.
/// </summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
[MemoryDiagnoser]
public class LocalElementIndexBenchmarks
#pragma warning restore CA1515
{
    private XPathQName[] _names = null!;
    private object _value = null!;

    private const int Count = 50;

    /// <summary>Creates the names.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _value = new object();
        _names = new XPathQName[Count];
        for (var i = 0; i < Count; i++)
        {
            var n = i % 10 == 9 ? i - 9 : i;
            _names[i] = new XPathQName("urn:example:schema", "element" + n);
        }
    }

    /// <summary>One lookup per name.</summary>
    /// <returns>The index size.</returns>
    [Benchmark]
    public int TryAdd()
    {
        Dictionary<XPathQName, object>? types = null;
        foreach (var name in _names)
        {
            _ = (types ??= []).TryAdd(name, _value);
        }

        return types!.Count;
    }

    /// <summary>Two lookups per added name, one per repeated name.</summary>
    /// <returns>The index size.</returns>
    [Benchmark(Baseline = true)]
    public int ContainsKeyAndIndexer()
    {
        Dictionary<XPathQName, object>? types = null;
        foreach (var name in _names)
        {
            types ??= [];
            if (!types.ContainsKey(name))
            {
                types[name] = _value;
            }
        }

        return types!.Count;
    }
}
