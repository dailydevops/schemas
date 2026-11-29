#if NET10_0_OR_GREATER
namespace NetEvolve.Schemas.Xml.Tests.Unit.Contracts;

using System;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Sequence;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Model.Traversal;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Attributes;
using NetEvolve.Schemas.Xml.Tests.Unit.Input.Sequence;

/// <summary>A ref struct sink with a span field is accepted by the span, sequence and tree pumps on net10.0 and later.</summary>
public class RefStructSinkTests
{
    private const string Document =
        "<?xml version=\"1.0\"?><r xmlns:p=\"urn:p\" a=\"1\"><p:e b=\"x&amp;y\">café</p:e><!--c--><?t d?><f/></r>";

    private const string Doctype = "<!DOCTYPE a [<!ATTLIST a x CDATA \"d\"><!ELEMENT a EMPTY>]><a/>";

    private static string Expected(string xml)
    {
        using var reader = XmlPipelineReader.Create(xml.AsSpan());
        var sink = new RecordingXmlSink();
        _ = reader.Pump(ref sink);
        var text = new StringBuilder();
        foreach (var e in sink.Events)
        {
            _ = e.Kind switch
            {
                XmlEventKind.StartElement => text.Append('<').Append(sink.Names.GetString(e.Name.Local)),
                XmlEventKind.Attribute => text.Append('@')
                    .Append(sink.Names.GetString(e.Name.Local))
                    .Append('=')
                    .Append(e.Text),
                XmlEventKind.EndElement => text.Append('/').Append(sink.Names.GetString(e.Name.Local)),
                _ => text,
            };
        }

        return text.ToString();
    }

    [Test]
    public async Task Pump_PipelineReaderOverChars_RefStructSinkSeesTheClassSinkEvents() =>
        await Assert.That(Pump_PipelineReaderOverCharsTrace()).IsEqualTo(Expected(Document));

    private static string Pump_PipelineReaderOverCharsTrace()
    {
        using var reader = XmlPipelineReader.Create(Document.AsSpan());
        Span<char> buffer = stackalloc char[256];
        var sink = new SpanTraceSink(buffer);

        _ = reader.Pump(ref sink);

        return sink.Trace.ToString();
    }

    [Test]
    public async Task Pump_PipelineReaderOverBytes_RefStructSinkSeesTheClassSinkEvents() =>
        await Assert.That(Pump_PipelineReaderOverBytesTrace()).IsEqualTo(Expected(Document));

    private static string Pump_PipelineReaderOverBytesTrace()
    {
        using var reader = XmlPipelineReader.Create(Encoding.UTF8.GetBytes(Document).AsSpan());
        Span<char> buffer = stackalloc char[256];
        var sink = new SpanTraceSink(buffer);

        _ = reader.Pump(ref sink);

        return sink.Trace.ToString();
    }

    [Test]
    public async Task Pump_SequenceReaderSingleSegment_RefStructSinkSeesTheClassSinkEvents() =>
        await Assert.That(Pump_SequenceReaderSingleSegmentTrace()).IsEqualTo(Expected(Document));

    private static string Pump_SequenceReaderSingleSegmentTrace()
    {
        using var reader = XmlSequenceReader.Create(SequenceBuilder.Whole(Document.ToCharArray()));
        Span<char> buffer = stackalloc char[256];
        var sink = new SpanTraceSink(buffer);

        _ = reader.Pump(ref sink);

        return sink.Trace.ToString();
    }

    [Test]
    public async Task Pump_SequenceReaderMultiSegment_RefStructSinkSeesTheClassSinkEvents() =>
        await Assert.That(Pump_SequenceReaderMultiSegmentTrace()).IsEqualTo(Expected(Document));

    private static string Pump_SequenceReaderMultiSegmentTrace()
    {
        using var reader = XmlSequenceReader.Create(SequenceBuilder.Chunks(Document.ToCharArray(), 3));
        Span<char> buffer = stackalloc char[256];
        var sink = new SpanTraceSink(buffer);

        _ = reader.Pump(ref sink);

        return sink.Trace.ToString();
    }

    [Test]
    public async Task Pump_TreePump_RefStructSinkSeesTheClassSinkEvents() =>
        await Assert.That(TreePumpTrace()).IsEqualTo(Expected(Document));

    private static string TreePumpTrace()
    {
        var tree = XmlDocumentLoader.Load(Document.AsSpan());
        Span<char> buffer = stackalloc char[256];
        var sink = new SpanTraceSink(buffer);

        XmlTreePump.Pump(tree.Document, ref sink);

        return sink.Trace.ToString();
    }

    [Test]
    public async Task Pump_ClassSinkWithAttributeInfo_StillReceivesTheDeclarationFacts()
    {
        using var reader = XmlPipelineReader.Create(Doctype.AsSpan(), AttributeHarness.DtdOn);
        var sink = new InfoRecordingSink();

        _ = reader.Pump(ref sink);

        await Assert.That(sink.Infos.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Pump_SequenceReaderWithNullClassSink_ThrowsArgumentNullException()
    {
        using var reader = XmlSequenceReader.Create(SequenceBuilder.Whole(Document.ToCharArray()));
        IXmlSink? sink = null;

        var ex = await Assert.That(() => reader.Pump(ref sink!)).Throws<ArgumentNullException>();

        await Assert.That(ex!.ParamName).IsEqualTo("sink");
    }

    [Test]
    public async Task Pump_TreePumpWithNullClassSink_ThrowsArgumentNullException()
    {
        var tree = XmlDocumentLoader.Load(Document.AsSpan());
        IXmlSink? sink = null;

        await Assert.That(() => XmlTreePump.Pump(tree.Document, ref sink!)).Throws<ArgumentNullException>();
    }

    // Writes "<name", "@name=value" and "/name" into a caller-owned span: state a class sink would need a heap object for.
    private ref struct SpanTraceSink : IXmlSink
    {
        private readonly Span<char> _buffer;
        private int _length;

        public SpanTraceSink(Span<char> buffer)
        {
            _buffer = buffer;
            Names = new FakeNameTable();
        }

        public XmlNameTable Names { get; }

        public readonly ReadOnlySpan<char> Trace => _buffer[.._length];

        public void StartDocument(in XmlDeclaration declaration) { }

        public void EndDocument() { }

        public void StartElement(XmlName name, XmlPosition position)
        {
            Append('<');
            Append(Names.GetString(name.Local));
        }

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) { }

        public void Attribute(XmlName name, ReadOnlySpan<char> value)
        {
            Append('@');
            Append(Names.GetString(name.Local));
            Append('=');
            Append(value);
        }

        public void EndAttributes() { }

        public void EndElement(XmlName name)
        {
            Append('/');
            Append(Names.GetString(name.Local));
        }

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind) { }

        public void Comment(ReadOnlySpan<char> text) { }

        public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) { }

        public void Doctype(in XmlDoctypeInfo doctype) { }

        private void Append(char c) => _buffer[_length++] = c;

        private void Append(ReadOnlySpan<char> text)
        {
            text.CopyTo(_buffer[_length..]);
            _length += text.Length;
        }
    }
}
#endif
