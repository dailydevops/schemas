namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Pull;

using System;
using System.Buffers;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Sequence;
using NetEvolve.Schemas.Xml.Tests.Unit.Input.Sequence;
using NetEvolve.Schemas.Xml.Tests.Unit.Input.Stream;
using PipelineReader = NetEvolve.Schemas.Xml.Reader.Pipeline.XmlPipelineReader;

public class XmlPullReaderTests
{
    private const string Rich =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n<!--c-->\n<?pi data?>\n"
        + "<a xmlns=\"urn:d\" xmlns:p=\"urn:p\" x=\"1\" p:y=\"2&amp;3\">t&lt;<![CDATA[cd]]>x\r\n<p:b/><b>é</b></a>";

    private static string Push(string xml, XmlReaderOptions? options = null)
    {
        var sink = new PushDumpSink();
        using var reader = PipelineReader.Create(xml.AsSpan(), options);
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

        var trace = AccessorTrace("<p:a xmlns:p=\"urn:p\" k=\"v\">hi<!--c--></p:a>");

        await Assert
            .That(trace)
            .IsEqualTo(
                "StartDocument|\n"
                    + "StartElement|a/a|p|urn:p|line1\n"
                    + "NamespaceDeclaration||p|urn:p\n"
                    + "Attribute|k|||v/v\n"
                    + "EndAttributes\n"
                    + "Text||||hi|Text\n"
                    + "Comment||||c\n"
                    + "EndElement|a|p|urn:p\n"
                    + "EndDocument\n"
                    + "end:Completed"
            );
    }

    private static string AccessorTrace(string xml)
    {
        using var reader = XmlPullReader.Create(xml);
        var trace = new StringBuilder();
        while (reader.Read())
        {
            _ = trace.Append(reader.EventKind);
            switch (reader.EventKind)
            {
                case XmlEventKind.StartElement:
                    _ = trace
                        .Append('|')
                        .Append(reader.LocalName)
                        .Append('/')
                        .Append(reader.LocalNameSpan)
                        .Append('|')
                        .Append(reader.Prefix)
                        .Append('|')
                        .Append(reader.NamespaceUri)
                        .Append("|line")
                        .Append(reader.ElementPosition.Line);
                    break;
                case XmlEventKind.NamespaceDeclaration:
                    _ = trace.Append("||").Append(reader.Prefix).Append('|').Append(reader.NamespaceUri);
                    break;
                case XmlEventKind.Attribute:
                    _ = trace
                        .Append('|')
                        .Append(reader.LocalName)
                        .Append("|||")
                        .Append(reader.Value)
                        .Append('/')
                        .Append(reader.ValueSpan);
                    break;
                case XmlEventKind.Text:
                    _ = trace.Append("||||").Append(reader.Value).Append('|').Append(reader.TextKind);
                    break;
                case XmlEventKind.Comment:
                    _ = trace.Append("||||").Append(reader.Value);
                    break;
                case XmlEventKind.EndElement:
                    _ = trace
                        .Append('|')
                        .Append(reader.LocalName)
                        .Append('|')
                        .Append(reader.Prefix)
                        .Append('|')
                        .Append(reader.NamespaceUri);
                    break;
                case XmlEventKind.StartDocument:
                    _ = trace.Append('|').Append(reader.Value);
                    break;
                default:
                    break;
            }

            _ = trace.Append('\n');
        }

        return trace.Append("end:").Append(reader.Status).ToString();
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
        using (var push = PipelineReader.Create(xml.AsSpan()))
        {
            _ = push.Pump(ref sink);
            using var reader = XmlPullReader.Create(xml);

            await Assert.That(PullDump.Sync(reader)).IsEqualTo(sink.Finish());
            await Assert.That(reader.Status).IsEqualTo(XmlReadStatus.Error);
            await Assert.That(reader.Diagnostic).IsNotNull();
            await Assert.That(reader.Diagnostic!.Code).IsEqualTo(push.Diagnostic!.Code);
            await Assert.That(ReadOnce(reader)).IsFalse();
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
    public async Task Read_CoreStaysHungry_EndsWithoutAnEvent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var inner = new HungryReader();
        using var reader = XmlPullReader.Create(inner);

        var dump = PullDump.Sync(reader);

        await Assert.That(dump).IsEqualTo("SD ||-\nC x\n");
        await Assert.That(reader.Status).IsEqualTo(XmlReadStatus.NeedMoreData);
        await Assert.That(inner.Pumps).IsEqualTo(2);
    }

    [Test]
    public async Task Dispose_DisposesTheWrappedReaderAndStopsReading(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var inner = new HungryReader();
        var reader = XmlPullReader.Create(inner);
        reader.Dispose();
        reader.Dispose();

        await Assert.That(inner.Disposed).IsTrue();
        await Assert.That(() => ReadOnce(reader)).Throws<ObjectDisposedException>();
        await Assert.That(async () => await reader.ReadAsync(cancellationToken)).Throws<ObjectDisposedException>();
    }

    private static bool ReadOnce(XmlPullReader reader) => reader.Read();

    [Test]
    public async Task Dispose_LeaveOpenFalse_DisposesTheStream(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var stream = new MemoryStream(Encoding.UTF8.GetBytes("<a/>"));
        var reader = XmlPullReader.Create(stream, leaveOpen: false);
        _ = await reader.ReadAsync(cancellationToken);
        reader.Dispose();

        await Assert.That(stream.CanRead).IsFalse();

        var syncStream = new MemoryStream(Encoding.UTF8.GetBytes("<a/>"));
        var syncReader = XmlPullReader.Create(syncStream, leaveOpen: false);
        syncReader.Dispose();
        await Assert.That(syncStream.CanRead).IsFalse();

        using var kept = new MemoryStream(Encoding.UTF8.GetBytes("<a/>"));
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
        await Assert.That(ReadOnce(reader)).IsTrue();
        await Assert.That(reader.EventKind).IsEqualTo(XmlEventKind.StartElement);
    }

    [Test]
    public async Task ReadAsync_SequenceAndAfterTheEnd_FollowTheSyncPath(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sequence = SequenceBuilder.Chunks(Rich.ToCharArray(), 4);
        using var reader = XmlPullReader.Create(XmlSequenceReader.Create(sequence));

        await Assert.That(await PullDump.AsyncDump(reader, cancellationToken)).IsEqualTo(Push(Rich));
        await Assert.That(await reader.ReadAsync(cancellationToken)).IsFalse();
        await Assert.That(reader.EventKind).IsNull();
        await Assert.That(reader.Position.CharOffset).IsEqualTo(Rich.Length);
    }

    [Test]
    public async Task Read_SharedNameTable_ResolvesTheNamesOfTheReader(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var table = new NetEvolve.Schemas.Xml.Text.NameTable.SpanInterningNameTable(1000);
        using var inner = PipelineReader.Create("<a/>".AsSpan());
        using var reader = XmlPullReader.Create(inner, table);

        await Assert.That(ReferenceEquals(reader.Names, table)).IsTrue();
        await Assert.That(PullDump.Sync(reader)).Contains("SE :a{}");
    }

    [Test]
    public async Task Read_LargeDocument_GrowsTheQueueAndMatchesThePushEvents(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var xml = "<r>" + new string('x', 5000) + string.Concat(Enumerable.Repeat("<i a=\"1\"/>", 100)) + "</r>";
        using var reader = XmlPullReader.Create(xml);

        await Assert.That(PullDump.Sync(reader)).IsEqualTo(Push(xml));
    }

    [Test]
    public async Task Create_NullArguments_Throw(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(() => XmlPullReader.Create((string)null!)).Throws<ArgumentNullException>();
        await Assert.That(() => XmlPullReader.Create((IXmlReader)null!)).Throws<ArgumentNullException>();
        await Assert.That(() => XmlPullReader.Create((Stream)null!)).Throws<ArgumentNullException>();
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
        public int Pumps { get; private set; }

        public bool Disposed { get; private set; }

        public XmlPosition Position => default;

        public XmlPosition TokenStart => default;

        public XmlDiagnostic? Diagnostic => null;

        public XmlReadStatus Pump<TSink>(ref TSink sink)
            where TSink : IXmlSink
#if NET10_0_OR_GREATER
                ,
                allows ref struct
#endif
        {
            if (Pumps++ == 0)
            {
                sink.StartDocument(default);
                sink.Comment("x");
            }

            return XmlReadStatus.NeedMoreData;
        }

        public void Dispose() => Disposed = true;
    }
}
