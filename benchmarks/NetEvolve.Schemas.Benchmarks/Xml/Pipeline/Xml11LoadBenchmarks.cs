namespace NetEvolve.Schemas.Benchmarks.Xml.Pipeline;

using System.Text;
using System.Xml.Linq;
using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>
/// Loads of the pipeline corpus declared <c>version="1.1"</c>: plain, with NEL and LINE SEPARATOR line ends, and with
/// character references to restricted characters. The 1.0 targets of <see cref="DocumentLoadBenchmarks"/> and
/// <see cref="StreamLoadBenchmarks"/> are the reference; <c>System.Xml</c> reads no XML 1.1, so the baseline loads the 1.0 corpus with <c>XDocument.Load</c>.
/// </summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class Xml11LoadBenchmarks
#pragma warning restore CA1515
{
    private static readonly XmlReaderOptions Options = XmlReaderOptions.Default.WithXml11Processing(true);

    private readonly byte[] _reference = PipelineBenchmarkInput.Document;
    private readonly byte[] _plain = Variant(static t => t);
    private readonly byte[] _lineEnds = Variant(static t =>
        t.Replace("</description>", $"{(char)0x85}x{(char)0x2028}y</description>", StringComparison.Ordinal)
    );
    private readonly byte[] _references = Variant(static t =>
        t.Replace("</description>", "&#x1;&#x7F;&#x9F;</description>", StringComparison.Ordinal)
    );

    private static byte[] Variant(Func<string, string> edit)
    {
        var text = Encoding.UTF8.GetString(PipelineBenchmarkInput.Document);
        return Encoding.UTF8.GetBytes(
            edit(text).Replace("version=\"1.0\"", "version=\"1.1\"", StringComparison.Ordinal)
        );
    }

    /// <summary>Checks that every variant loads as version 1.1.</summary>
    [GlobalSetup]
    public void Setup()
    {
        foreach (var input in new[] { _plain, _lineEnds, _references })
        {
            if (XmlDocumentLoader.Load(input.AsSpan(), Options).Version != "1.1")
            {
                throw new InvalidOperationException("The document is not read as XML 1.1.");
            }
        }
    }

    /// <summary>Baseline: <c>XDocument.Load</c> reads the 1.0 corpus, the same infoset without the 1.1 declaration.</summary>
    /// <returns>The document.</returns>
    [Benchmark(Baseline = true)]
    public XDocument LoadDocument11SystemXml()
    {
        using var stream = new MemoryStream(_reference, writable: false);
        return XDocument.Load(stream);
    }

    /// <summary>Loads the plain 1.1 document from a span.</summary>
    /// <returns>The tree.</returns>
    [Benchmark]
    public XmlDocumentTree LoadDocument11() => XmlDocumentLoader.Load(_plain.AsSpan(), Options);

    /// <summary>Loads the 1.1 document with NEL and LINE SEPARATOR in the text.</summary>
    /// <returns>The tree.</returns>
    [Benchmark]
    public XmlDocumentTree LoadDocument11LineEnds() => XmlDocumentLoader.Load(_lineEnds.AsSpan(), Options);

    /// <summary>Loads the 1.1 document with references to restricted characters.</summary>
    /// <returns>The tree.</returns>
    [Benchmark]
    public XmlDocumentTree LoadDocument11RestrictedReferences() =>
        XmlDocumentLoader.Load(_references.AsSpan(), Options);

    /// <summary>Loads the plain 1.1 document from a stream.</summary>
    /// <returns>The tree.</returns>
    [Benchmark]
#pragma warning disable NE0010, VSTHRD200 // A benchmark takes no parameters; the name is the target name.
    public async ValueTask<XmlDocumentTree> LoadStream11()
#pragma warning restore NE0010, VSTHRD200
    {
        using var stream = new MemoryStream(_plain, writable: false);
        return await XmlDocumentLoader.LoadAsync(stream, Options).ConfigureAwait(false);
    }
}
