namespace NetEvolve.Schemas.Benchmarks.Xml.Sinks;

using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Benchmarks.Xml.Reader;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>
/// Copies the <c>id</c> attribute value of the small document into a caller buffer: a class sink with its own array
/// against a ref struct sink that writes into a stack buffer (net10.0 and later).
/// </summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
[Config(typeof(ReaderBenchmarkConfig))]
public class SmallRefStructSinkBenchmarks
#pragma warning restore CA1515
{
    private readonly string _document = ReaderBenchmarkInput.Small;
    private readonly XmlNameTable _names = new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames);

    /// <summary>Baseline: a class sink that owns the destination array.</summary>
    /// <returns>The number of copied characters.</returns>
    [Benchmark(Baseline = true)]
    public int ClassSink()
    {
        using var reader = XmlPipelineReader.Create(_document.AsSpan());
        var sink = new IdClassSink(_names);
        _ = reader.Pump(ref sink);
        return sink.Length;
    }

    /// <summary>A ref struct sink over a stack buffer.</summary>
    /// <returns>The number of copied characters.</returns>
    [Benchmark]
    public int RefStructSink()
    {
        using var reader = XmlPipelineReader.Create(_document.AsSpan());
        Span<char> buffer = stackalloc char[32];
        var sink = new IdRefStructSink(_names, buffer);
        _ = reader.Pump(ref sink);
        return sink.Length;
    }

    private sealed class IdClassSink : IXmlSink
    {
        private readonly char[] _buffer = new char[32];

        public IdClassSink(XmlNameTable names) => Names = names;

        public XmlNameTable Names { get; }

        public int Length { get; private set; }

        public void StartDocument(in XmlDeclaration declaration) { }

        public void EndDocument() { }

        public void StartElement(XmlName name, XmlPosition position) { }

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) { }

        public void Attribute(XmlName name, ReadOnlySpan<char> value)
        {
            if (Length == 0 && Names.GetString(name.Local) == "id")
            {
                value.CopyTo(_buffer);
                Length = value.Length;
            }
        }

        public void EndAttributes() { }

        public void EndElement(XmlName name) { }

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind) { }

        public void Comment(ReadOnlySpan<char> text) { }

        public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) { }

        public void Doctype(in XmlDoctypeInfo doctype) { }
    }

    private ref struct IdRefStructSink : IXmlSink
    {
        private readonly Span<char> _buffer;

        public IdRefStructSink(XmlNameTable names, Span<char> buffer)
        {
            Names = names;
            _buffer = buffer;
        }

        public XmlNameTable Names { get; }

        public int Length { get; private set; }

        public readonly void StartDocument(in XmlDeclaration declaration) { }

        public readonly void EndDocument() { }

        public readonly void StartElement(XmlName name, XmlPosition position) { }

        public readonly void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) { }

        public void Attribute(XmlName name, ReadOnlySpan<char> value)
        {
            if (Length == 0 && Names.GetString(name.Local) == "id")
            {
                value.CopyTo(_buffer);
                Length = value.Length;
            }
        }

        public readonly void EndAttributes() { }

        public readonly void EndElement(XmlName name) { }

        public readonly void Text(ReadOnlySpan<char> text, XmlTextKind kind) { }

        public readonly void Comment(ReadOnlySpan<char> text) { }

        public readonly void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) { }

        public readonly void Doctype(in XmlDoctypeInfo doctype) { }
    }
}
