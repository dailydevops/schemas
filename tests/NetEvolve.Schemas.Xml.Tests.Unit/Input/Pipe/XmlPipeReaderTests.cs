#if NET10_0_OR_GREATER
namespace NetEvolve.Schemas.Xml.Tests.Unit.Input.Pipe;

using System;
using System.IO;
using System.IO.Pipelines;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Pipe;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>The pipe reader input (#75) gives the events, positions, and errors of the span path, whatever the read boundaries.</summary>
public class XmlPipeReaderTests
{
    private const string Document =
        "<?xml version=\"1.0\"?><r xmlns:p=\"urn:p\" a=\"1\"><p:e b=\"x&amp;y\">café €</p:e><!--c--><?t d?><![CDATA[x<y]]><f/></r>";

    private static RecordingXmlSink NewSink() =>
        new(new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames));

    private static string Project(RecordingXmlSink sink) =>
        string.Join(
            "|",
            sink.Events.Select(e =>
                $"{e.Kind}:{(e.Kind is XmlEventKind.StartElement or XmlEventKind.EndElement ? sink.Names.GetString(e.Name.Local) : e.Text)}:{e.TextKind}"
            )
        );

    private static string Expected(byte[] bytes)
    {
        using var reader = XmlPipelineReader.Create(bytes.AsSpan());
        var sink = NewSink();
        _ = reader.Pump(ref sink);
        return Project(sink);
    }

    private static async Task<(XmlReadStatus Status, string Events, XmlDiagnostic? Diagnostic)> ReadAsync(
        PipeReader pipe,
        CancellationToken cancellationToken,
        bool leaveOpen = true
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var reader = new XmlPipeReader<RecordingXmlSink>(pipe, NewSink(), leaveOpen: leaveOpen);
        var status = await reader.ReadAsync(cancellationToken);
        return (status, Project(reader.Sink), reader.Diagnostic);
    }

    private static byte[][] SplitAt(byte[] bytes, int index) => [bytes[..index], bytes[index..]];

    [Test]
    public async Task ReadAsync_DocumentSplitAtEveryByteBoundary_GivesTheEventsOfTheSpanPath(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var bytes = Encoding.UTF8.GetBytes(Document);
        var expected = Expected(bytes);

        for (var index = 0; index <= bytes.Length; index++)
        {
            var (status, events, _) = await ReadAsync(new ChunkedPipeReader(SplitAt(bytes, index)), cancellationToken);

            await Assert.That(status).IsEqualTo(XmlReadStatus.Completed);
            await Assert.That(events).IsEqualTo(expected);
        }
    }

    [Test]
    public async Task ReadAsync_DocumentOneByteAtATime_GivesTheEventsOfTheSpanPath(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var bytes = Encoding.UTF8.GetBytes(Document);
        var chunks = bytes.Select(b => new[] { b }).ToArray();

        var (status, events, _) = await ReadAsync(new ChunkedPipeReader(chunks), cancellationToken);

        await Assert.That(status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(events).IsEqualTo(Expected(bytes));
    }

    [Test]
    public async Task ReadAsync_Utf16Document_GivesTheEventsOfTheSpanPath(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var bytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("<a>€</a>")).ToArray();

        var (status, events, _) = await ReadAsync(new ChunkedPipeReader(SplitAt(bytes, 7)), cancellationToken);

        await Assert.That(status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(events).IsEqualTo(Expected(bytes));
    }

    [Test]
    public async Task ReadAsync_RealPipe_GivesTheEventsOfTheSpanPath(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var bytes = Encoding.UTF8.GetBytes(Document);
        var pipe = new Pipe();
        _ = await pipe.Writer.WriteAsync(bytes.AsMemory(0, 10), cancellationToken);
        _ = await pipe.Writer.WriteAsync(bytes.AsMemory(10), cancellationToken);
        await pipe.Writer.CompleteAsync();

        var (status, events, _) = await ReadAsync(pipe.Reader, cancellationToken);

        await Assert.That(status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(events).IsEqualTo(Expected(bytes));
    }

    [Test]
    public async Task ReadAsync_MalformedDocument_ReportsTheErrorOfTheSpanPath(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var bytes = Encoding.UTF8.GetBytes("<a><b></a>");
        using var span = XmlPipelineReader.Create(bytes.AsSpan());
        var spanSink = NewSink();
        _ = span.Pump(ref spanSink);

        var (status, _, diagnostic) = await ReadAsync(new ChunkedPipeReader(SplitAt(bytes, 4)), cancellationToken);

        await Assert.That(status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(diagnostic!.Code).IsEqualTo(span.Diagnostic!.Code);
    }

    [Test]
    public async Task ReadAsync_CompletionWithError_ThrowsThatError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var pipe = new Pipe();
        _ = await pipe.Writer.WriteAsync("<a><b"u8.ToArray(), cancellationToken);
        await pipe.Writer.CompleteAsync(new IOException("boom"));

        var failure = await Assert
            .That(async () => await ReadAsync(pipe.Reader, cancellationToken))
            .Throws<IOException>();

        await Assert.That(failure!.Message).IsEqualTo("boom");
    }

    [Test]
    public async Task ReadAsync_CanceledBeforeTheRead_ThrowsOperationCanceledException(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var pipe = new Pipe();
        await using var reader = new XmlPipeReader<RecordingXmlSink>(pipe.Reader, NewSink());

        _ = await Assert.That(async () => await reader.ReadAsync(source.Token)).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task ReadAsync_CanceledWhileWaitingForData_ThrowsOperationCanceledException(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = new CancellationTokenSource();
        var pipe = new Pipe();
        _ = await pipe.Writer.WriteAsync("<a>"u8.ToArray(), cancellationToken);
        source.CancelAfter(TimeSpan.FromMilliseconds(50));

        _ = await Assert
            .That(async () => await ReadAsync(pipe.Reader, source.Token))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Dispose_WithLeaveOpenFalse_CompletesThePipeReader(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var chunked = new ChunkedPipeReader([Encoding.UTF8.GetBytes("<a/>")]);

        _ = await ReadAsync(chunked, cancellationToken, leaveOpen: false);

        await Assert.That(chunked.Completed).IsTrue();
    }

    [Test]
    public async Task Dispose_WithLeaveOpenTrue_LeavesThePipeReaderOpen(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var chunked = new ChunkedPipeReader([Encoding.UTF8.GetBytes("<a/>")]);

        _ = await ReadAsync(chunked, cancellationToken, leaveOpen: true);

        await Assert.That(chunked.Completed).IsFalse();
    }

    [Test]
    public void Dispose_Synchronous_WithLeaveOpenFalse_CompletesThePipeReader()
    {
        var chunked = new ChunkedPipeReader([Encoding.UTF8.GetBytes("<a/>")]);
        var reader = new XmlPipeReader<RecordingXmlSink>(chunked, NewSink(), leaveOpen: false);

        reader.Dispose();

        if (!chunked.Completed)
        {
            throw new InvalidOperationException("The pipe reader was not completed.");
        }
    }

    [Test]
    public async Task Constructor_NullArgument_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sink = NewSink();
        var pipe = new Pipe();

        _ = await Assert.That(() => new XmlPipeReader<RecordingXmlSink>(null!, sink)).Throws<ArgumentNullException>();
        _ = await Assert
            .That(() => new XmlPipeReader<RecordingXmlSink>(pipe.Reader, null!))
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task Position_AfterTheRead_IsTheEndOfTheDocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var reader = new XmlPipeReader<RecordingXmlSink>(
            new ChunkedPipeReader([Encoding.UTF8.GetBytes("<a/>")]),
            NewSink()
        );

        _ = await reader.ReadAsync(cancellationToken);

        await Assert.That(reader.Position.CharOffset).IsEqualTo(4L);
    }
}
#endif
