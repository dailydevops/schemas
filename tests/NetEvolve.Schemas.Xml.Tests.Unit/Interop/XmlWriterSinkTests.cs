namespace NetEvolve.Schemas.Xml.Tests.Unit.Interop;

using System;
using System.Buffers;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Interop;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Model.Traversal;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Text.NameTable;
using LibraryXmlWriter = NetEvolve.Schemas.Xml.Writer.XmlWriter;
using XmlDeclaration = NetEvolve.Schemas.Xml.Contracts.XmlDeclaration;
using XmlNameTable = NetEvolve.Schemas.Xml.Contracts.XmlNameTable;

public class XmlWriterSinkTests
{
    private const string Source =
        "<?xml version=\"1.0\"?>"
        + "<root xmlns=\"urn:d\" xmlns:p=\"urn:p\" id=\"1\" p:lang=\"en\">"
        + "<p:child xmlns:p=\"urn:q\" a=\"x &amp; y\"/>"
        + "<!--c--><?pi data?>t &lt; u<e xmlns=\"\"/>"
        + "</root>";

    private static string ThroughSink(string xml, XmlWriterSettings? settings = null)
    {
        var output = new StringWriter();
        using (
            var writer = XmlWriter.Create(
                output,
                settings ?? new XmlWriterSettings { OmitXmlDeclaration = true, NewLineChars = "\n" }
            )
        )
        {
            using var reader = XmlPipelineReader.Create(xml.AsSpan());
            var sink = new XmlWriterSink(writer, new SpanInterningNameTable(10_000));
            var status = reader.Pump(ref sink);
            if (status != XmlReadStatus.Completed)
            {
                throw new InvalidOperationException(status.ToString());
            }
        }

        return output.ToString();
    }

    private static string ThroughLibraryWriter(string xml)
    {
        var buffer = new ArrayBufferWriter<char>();
        var names = new SpanInterningNameTable(10_000);
        using var writer = new LibraryXmlWriter(buffer, names);
        using var reader = XmlPipelineReader.Create(xml.AsSpan());
        var sink = (IXmlSink)new ForwardingSink(writer);
        _ = reader.Pump(ref sink);
        return buffer.WrittenSpan.ToString();
    }

    private static void Drive(Action<XmlWriterSink, XmlNameTable> script, out string text, bool flush = true)
    {
        var output = new StringWriter();
        var names = new SpanInterningNameTable(10_000);
        using var writer = XmlWriter.Create(output, new XmlWriterSettings { OmitXmlDeclaration = true });
        script(new XmlWriterSink(writer, names), names);
        if (flush)
        {
            writer.Flush();
        }

        text = output.ToString();
    }

    [Test]
    public async Task Pump_ReaderEvents_AreEquivalentToTheOutputOfTheLibraryWriter(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var viaSink = XDocument.Parse(ThroughSink(Source));
        var viaLibrary = XDocument.Parse(ThroughLibraryWriter(Source));

        await Assert.That(XNode.DeepEquals(viaSink, viaLibrary)).IsTrue();
    }

    [Test]
    public async Task Pump_Tree_IsEquivalentToTheOutputOfTheLibraryWriter(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = XmlDocumentLoader.Load(Source.AsSpan());
        var output = new StringWriter();
        using (var writer = XmlWriter.Create(output, new XmlWriterSettings { OmitXmlDeclaration = true }))
        {
            XmlTreePump.Pump(tree.Document, new XmlWriterSink(writer, tree.Names));
        }

        await Assert.That(XNode.DeepEquals(XDocument.Parse(output.ToString()), XDocument.Parse(Source))).IsTrue();
    }

    [Test]
    public async Task StartDocument_WithDeclarationAndStandalone_WritesTheDeclaration(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var text = ThroughSink("<?xml version=\"1.0\" standalone=\"yes\"?><a/>", new XmlWriterSettings());

        await Assert.That(text).StartsWith("<?xml version=\"1.0\"");
        await Assert.That(text).Contains("standalone=\"yes\"");
    }

    [Test]
    public async Task StartDocument_WithDeclarationWithoutStandalone_WritesNoStandalone(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var text = ThroughSink("<?xml version=\"1.0\"?><a/>", new XmlWriterSettings());

        await Assert.That(text).StartsWith("<?xml version=\"1.0\"");
        await Assert.That(text).DoesNotContain("standalone");
    }

    [Test]
    public async Task StartDocument_WithoutDeclaration_LeavesTheDeclarationToTheWriterSettings(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var omitted = ThroughSink("<a/>");
        var byDefault = ThroughSink("<a/>", new XmlWriterSettings());

        await Assert.That(omitted).IsEqualTo("<a />");
        await Assert.That(byDefault).StartsWith("<?xml");
    }

    [Test]
    public async Task Text_OfKindCData_IsWrittenAsCDataSection(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ThroughSink("<a><![CDATA[x < y]]></a>")).IsEqualTo("<a><![CDATA[x < y]]></a>");
    }

    [Test]
    public async Task Text_OfKindReferenceAndLineBreak_IsWrittenAsEscapedCharacters(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ThroughSink("<a>1 &amp; 2 &lt; 3\n4</a>")).IsEqualTo("<a>1 &amp; 2 &lt; 3\n4</a>");
    }

    [Test]
    public async Task NamespaceDeclaration_OfPrefixWithEmptyUri_IsSkipped(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Drive(
            (sink, names) =>
            {
                sink.StartElement(names.Intern("", "a", ""), default);
                sink.NamespaceDeclaration(names.Intern("p"), names.Intern(""));
                sink.EndAttributes();
                sink.EndElement(names.Intern("", "a", ""));
            },
            out var text
        );

        await Assert.That(text).IsEqualTo("<a />");
    }

    [Test]
    public async Task NamespaceDeclaration_OfDefaultNamespaceUndeclared_WritesEmptyXmlns(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(ThroughSink("<r xmlns=\"urn:d\"><e xmlns=\"\"/></r>"))
            .IsEqualTo("<r xmlns=\"urn:d\"><e xmlns=\"\" /></r>");
    }

    [Test]
    public async Task Doctype_IsWrittenBeforeTheRoot(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Drive(
            (sink, names) =>
            {
                sink.Doctype(new XmlDoctypeInfo("a", "", "a.dtd", "<!ELEMENT a EMPTY>"));
                sink.StartElement(names.Intern("", "a", ""), default);
                sink.EndAttributes();
                sink.EndElement(names.Intern("", "a", ""));
            },
            out var text
        );

        await Assert.That(text).IsEqualTo("<!DOCTYPE a SYSTEM \"a.dtd\"[<!ELEMENT a EMPTY>]><a />");
    }

    [Test]
    public async Task Doctype_WithPublicIdAndNoSubset_WritesPublicIdentifier(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Drive(
            (sink, names) =>
            {
                sink.Doctype(new XmlDoctypeInfo("a", "-//X//EN", "a.dtd", ""));
                sink.StartElement(names.Intern("", "a", ""), default);
                sink.EndAttributes();
                sink.EndElement(names.Intern("", "a", ""));
            },
            out var text
        );

        await Assert.That(text).IsEqualTo("<!DOCTYPE a PUBLIC \"-//X//EN\" \"a.dtd\"><a />");
    }

    [Test]
    public async Task EndDocument_FlushesTheWriterWithoutDisposingIt(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Drive(
            (sink, names) =>
            {
                sink.StartDocument(new XmlDeclaration("1.0".AsSpan(), default, null));
                sink.StartElement(names.Intern("", "a", ""), default);
                sink.EndAttributes();
                sink.EndElement(names.Intern("", "a", ""));
                sink.EndDocument();
            },
            out var text,
            flush: false
        );

        await Assert.That(text).Contains("<a />");
    }

    [Test]
    public async Task Constructor_NullArgument_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var writer = XmlWriter.Create(new StringWriter());
        var names = new SpanInterningNameTable(10);

        _ = await Assert.That(() => new XmlWriterSink(null!, names)).Throws<ArgumentNullException>();
        _ = await Assert.That(() => new XmlWriterSink(writer, null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task Names_AreTheTableOfTheConstructor(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var writer = XmlWriter.Create(new StringWriter());
        var names = new SpanInterningNameTable(10);

        await Assert.That(new XmlWriterSink(writer, names).Names).IsSameReferenceAs(names);
    }
}
