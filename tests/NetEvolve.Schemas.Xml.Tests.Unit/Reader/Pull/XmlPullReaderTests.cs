namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Pull;

using System;
using System.Buffers;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Stream;
using NetEvolve.Schemas.Xml.Tests.Unit.Input.Sequence;
using NetEvolve.Schemas.Xml.Tests.Unit.Input.Stream;

public class XmlPullReaderTests
{
    private const string Rich =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n<!--c-->\n<?pi data?>\n"
        + "<a xmlns=\"urn:d\" xmlns:p=\"urn:p\" x=\"1\" p:y=\"2&amp;3\">t&lt;<![CDATA[cd]]>x\r\n<p:b/><b>é</b></a>";

    private static string Push(string xml, XmlReaderOptions? options = null)
    {
        var sink = new PushDumpSink();
        using var reader = Reader.Pipeline.XmlPipelineReader.Create(xml.AsSpan(), options);
        _ = reader.Pump(ref sink);
        return sink.Finish();
    }

    [Test]
    public async Task Read_StringInput_MatchesThePushEvents(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var reader = XmlPullReader.Create(Rich);

        await Assert.That(PullDump.Sync(reader)).IsEqualTo(Push(Rich));
        await Assert.That(reader.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(reader.EventKind).IsNull();
    }

    [Test]
    public async Task Read_SpanAndByteInput_MatchesThePushEvents(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var chars = XmlPullReader.Create(Rich.AsSpan());
        using var bytes = XmlPullReader.Create(Encoding.UTF8.GetBytes(Rich).AsSpan());

        await Assert.That(PullDump.Sync(chars)).IsEqualTo(Push(Rich));
        await Assert.That(PullDump.Sync(bytes)).IsEqualTo(Push(Rich));
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    [Arguments(7)]
    public async Task Read_ChunkedSequence_MatchesThePushEvents(int size, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sequence = SequenceBuilder.Chunks(Rich.ToCharArray(), size);
        using var reader = XmlPullReader.Create(XmlSequenceReader.Create(sequence));

        await Assert.That(PullDump.Sync(reader)).IsEqualTo(Push(Rich));
    }

    [Test]
    [Arguments(1)]
    [Arguments(5)]
    [Arguments(4096)]
    public async Task ReadAsync_ChunkedStream_MatchesThePushEvents(int size, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = new ChunkedReadStream(Encoding.UTF8.GetBytes(Rich), _ => size);
        using var reader = XmlPullReader.Create(stream);

        await Assert.That(await PullDump.AsyncDump(reader, cancellationToken)).IsEqualTo(Push(Rich));
        await Assert.That(reader.Status).IsEqualTo(XmlReadStatus.Completed);
    }

    [Test]
    public async Task Read_StreamInput_MatchesThePushEvents(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Rich));
        using var reader = XmlPullReader.Create(stream);

        await Assert.That(PullDump.Sync(reader)).IsEqualTo(Push(Rich));
    }

    [Test]
    public async Task Read_Accessors_DescribeTheCurrentEvent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var reader = XmlPullReader.Create("<p:a xmlns:p=\"urn:p\" k=\"v\">hi<!--c--></p:a>");

        await Assert.That(reader.Read()).IsTrue(); // StartDocument
        await Assert.That(reader.EventKind).IsEqualTo(XmlEventKind.StartDocument);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.EventKind).IsEqualTo(XmlEventKind.StartElement);
        await Assert.That(reader.LocalName).IsEqualTo("a");
        await Assert.That(reader.LocalNameSpan.SequenceEqual("a".AsSpan())).IsTrue();
        await Assert.That(reader.Prefix).IsEqualTo("p");
        await Assert.That(reader.NamespaceUri).IsEqualTo("urn:p");
        await Assert.That(reader.Name.Local.IsEmpty).IsFalse();
        await Assert.That(reader.ElementPosition.Line).IsEqualTo(1);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.EventKind).IsEqualTo(XmlEventKind.NamespaceDeclaration);
        await Assert.That(reader.Prefix).IsEqualTo("p");
        await Assert.That(reader.NamespaceUri).IsEqualTo("urn:p");
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.EventKind).IsEqualTo(XmlEventKind.Attribute);
        await Assert.That(reader.Value).IsEqualTo("v");
        await Assert.That(reader.ValueSpan.SequenceEqual("v".AsSpan())).IsTrue();
        await Assert.That(reader.Read()).IsTrue(); // EndAttributes
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.EventKind).IsEqualTo(XmlEventKind.Text);
        await Assert.That(reader.TextKind).IsEqualTo(XmlTextKind.Text);
        await Assert.That(reader.Value).IsEqualTo("hi");
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.Value).IsEqualTo("c");
        await Assert.That(reader.Position.CharOffset).IsGreaterThan(0L);
        await Assert.That(reader.TokenStart.CharOffset).IsGreaterThan(0L);
    }

    [Test]
    public async Task Read_BeforeTheFirstRead_AccessorsAreEmpty(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var reader = XmlPullReader.Create("<a/>");

        await Assert.That(reader.EventKind).IsNull();
        await Assert.That(reader.Value).IsEqualTo(string.Empty);
        await Assert.That(reader.LocalName).IsEqualTo(string.Empty);
        await Assert.That(reader.Prefix).IsEqualTo(string.Empty);
        await Assert.That(reader.NamespaceUri).IsEqualTo(string.Empty);
        await Assert.That(reader.ValueSpan.IsEmpty).IsTrue();
        await Assert.That(reader.LocalNameSpan.IsEmpty).IsTrue();
        await Assert.That(reader.Status).IsEqualTo(XmlReadStatus.NeedMoreData);
        await Assert.That(reader.Diagnostic).IsNull();
    }

    [Test]
    [Arguments("<a><b></a>")]
    [Arguments("<a x='1' x='2'/>")]
    [Arguments("<a>")]
    [Arguments("")]
    public async Task Read_Malformed_ReportsTheEventsBeforeTheErrorAndThenFalse(
        string xml,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sink = new PushDumpSink();
        using (var push = Reader.Pipeline.XmlPipelineReader.Create(xml.AsSpan()))
        {
            _ = push.Pump(ref sink);
            using var reader = XmlPullReader.Create(xml);

            await Assert.That(PullDump.Sync(reader)).IsEqualTo(sink.Finish());
            await Assert.That(reader.Status).IsEqualTo(XmlReadStatus.Error);
            await Assert.That(reader.Diagnostic).IsNotNull();
            await Assert.That(reader.Diagnostic!.Code).IsEqualTo(push.Diagnostic!.Code);
            await Assert.That(reader.Read()).IsFalse();
        }
    }

    [Test]
    public async Task ReadAsync_MalformedStream_ReportsTheError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("<a><b></a>"));
        using var reader = XmlPullReader.Create(stream);

        _ = await PullDump.AsyncDump(reader, cancellationToken);

        await Assert.That(reader.Status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(reader.Diagnostic).IsNotNull();
    }

    [Test]
    public async Task Read_TruncatedSequence_EndsWithoutAnEventWhenTheCoreStaysHungry(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var reader = XmlPullReader.Create(new HungryReader());

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.EventKind).IsEqualTo(XmlEventKind.StartDocument);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.EventKind).IsEqualTo(XmlEventKind.Comment);
        await Assert.That(reader.Read()).IsFalse();
        await Assert.That(reader.Status).IsEqualTo(XmlReadStatus.NeedMoreData);
    }

    [Test]
    public async Task Dispose_DisposesTheWrappedReaderAndStopsReading(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var inner = new HungryReader();
        var reader = XmlPullReader.Create(inner);
        reader.Dispose();
        reader.Dispose();

        await Assert.That(inner.Disposed).IsTrue();
        _ = Assert.Throws<ObjectDisposedException>(() => reader.Read());
        await Assert.That(async () => await reader.ReadAsync(cancellationToken)).Throws<ObjectDisposedException>();
    }

    [Test]
    public async Task Dispose_LeaveOpenFalse_DisposesTheStream(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var stream = new MemoryStream(Encoding.UTF8.GetBytes("<a/>"));
        var reader = XmlPullReader.Create(stream, leaveOpen: false);
        _ = reader.Read();
        reader.Dispose();

        await Assert.That(stream.CanRead).IsFalse();

        var kept = new MemoryStream(Encoding.UTF8.GetBytes("<a/>"));
        XmlPullReader.Create(kept, leaveOpen: true).Dispose();
        await Assert.That(kept.CanRead).IsTrue();
    }

    [Test]
    public async Task ReadAsync_CanceledToken_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var reader = XmlPullReader.Create("<a/>");
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();

        await Assert.That(async () => await reader.ReadAsync(canceled.Token)).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Read_SyncAndAsyncMix_YieldOneSequence(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var reader = XmlPullReader.Create("<a/>");

        await Assert.That(await reader.ReadAsync(cancellationToken)).IsTrue();
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.EventKind).IsEqualTo(XmlEventKind.StartElement);
    }

    [Test]
    public async Task Create_NullArguments_Throw(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = Assert.Throws<ArgumentNullException>(() => XmlPullReader.Create((string)null!));
        _ = Assert.Throws<ArgumentNullException>(() => XmlPullReader.Create((IXmlReader)null!));
        _ = Assert.Throws<ArgumentNullException>(() => XmlPullReader.Create((Stream)null!));
        await Task.CompletedTask;
    }

    [Test]
    public async Task Read_Doctype_ReportsTheRootName(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string xml = "<!DOCTYPE a [<!ENTITY e \"v\">]><a>&e;</a>";
        var options = XmlReaderOptions.Default.WithDtdProcessing(true);
        using var reader = XmlPullReader.Create(xml, options);

        await Assert.That(PullDump.Sync(reader)).IsEqualTo(Push(xml, options));
    }

    [Test]
    public async Task Read_Utf16Stream_DecodesLikeThePushCore(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        byte[] bytes = [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("<a>é</a>")];
        using var reader = XmlPullReader.Create(new MemoryStream(bytes));

        await Assert.That(PullDump.Sync(reader)).IsEqualTo(Push("<a>é</a>"));
    }

    private sealed class HungryReader : IXmlReader, IDisposable
    {
        private int _pumps;

        public bool Disposed { get; private set; }

        public XmlPosition Position => default;

        public XmlPosition TokenStart => default;

        public XmlDiagnostic? Diagnostic => null;

        public XmlReadStatus Pump<TSink>(ref TSink sink)
            where TSink : IXmlSink
#if NET9_0_OR_GREATER
                ,
                allows ref struct
#endif
        {
            if (_pumps++ == 0)
            {
                sink.StartDocument(default);
                sink.Comment("x");
            }

            return XmlReadStatus.NeedMoreData;
        }

        public void Dispose() => Disposed = true;
    }
}
