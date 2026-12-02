namespace NetEvolve.Schemas.Xml.Tests.Unit.Input;

using System;
using System.Buffers;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Sequence;
using NetEvolve.Schemas.Xml.Input.Stream;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;
using NetEvolve.Schemas.Xml.Tests.Unit.Input.Sequence;
using NetEvolve.Schemas.Xml.Tests.Unit.Input.Stream;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>Byte offsets of diagnostics for byte and stream input (#401): the index of the first byte of the offending character.</summary>
public class ByteOffsetDiagnosticsTests
{
    // Multi-byte characters, CRLF, a surrogate pair and a line break before the error: the markup error is the invalid name start.
    private const string Broken = "<?xml version=\"1.0\"?>\r\n<r>é€\U0001F600 \r\n<a/>ü</r>\r\n<2/>";

    // 0 UTF-8, 1 UTF-8 with BOM, 2 UTF-16LE with BOM, 3 UTF-16BE with BOM, 4 UTF-32LE with BOM, 5 UTF-32BE with BOM.
    private static Encoding Encoder(int kind) =>
        kind switch
        {
            0 or 1 => new UTF8Encoding(false),
            2 => new UnicodeEncoding(false, true),
            3 => new UnicodeEncoding(true, true),
            4 => new UTF32Encoding(false, true),
            _ => new UTF32Encoding(true, true),
        };

    private static byte[] Preamble(int kind) =>
        kind == 0 ? []
        : kind == 1 ? [0xEF, 0xBB, 0xBF]
        : Encoder(kind).GetPreamble();

    private static byte[] Bytes(int kind, string xml) => [.. Preamble(kind), .. Encoder(kind).GetBytes(xml)];

    private static byte[] WithInvalidByte() =>
        [.. Encoding.UTF8.GetBytes("<r>é"), 0xFF, .. Encoding.UTF8.GetBytes("</r>")];

    // The offset of the first byte of the character at the reported char offset: the BOM counts, the char offset does not.
    private static long Expected(int kind, string xml, long charOffset) =>
        Preamble(kind).Length + Encoder(kind).GetByteCount(xml.AsSpan(0, (int)charOffset));

    [Test]
    [Arguments(0, 1, 1)]
    [Arguments(0, 1, 4096)]
    [Arguments(0, 3, 5)]
    [Arguments(0, 1000, 4096)]
    [Arguments(1, 1, 1)]
    [Arguments(1, 2, 7)]
    [Arguments(1, 1000, 4096)]
    [Arguments(2, 1, 1)]
    [Arguments(2, 3, 4)]
    [Arguments(2, 1000, 4096)]
    [Arguments(3, 1, 3)]
    [Arguments(3, 5, 4096)]
    [Arguments(4, 1, 1)]
    [Arguments(4, 3, 9)]
    [Arguments(5, 1, 2)]
    [Arguments(5, 1000, 4096)]
    public async Task Stream_ParserError_ReportsTheByteOffsetOfTheOffendingCharacter(
        int kind,
        int chunk,
        int bufferSize,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = new ChunkedReadStream(Bytes(kind, Broken), _ => chunk);
        using var reader = new XmlStreamReader<RecordingXmlSink>(stream, StreamRuns.NewSink(), null, bufferSize);

        var status = await reader.ReadAsync(cancellationToken);

        await Assert.That(status).IsEqualTo(XmlReadStatus.Error);
        var diagnostic = reader.Diagnostic!;
        await Assert.That(diagnostic.ByteOffset).IsEqualTo(Expected(kind, Broken, diagnostic.Position.CharOffset));
    }

    [Test]
    [Arguments(0, 1)]
    [Arguments(0, 3)]
    [Arguments(1, 2)]
    [Arguments(2, 1)]
    [Arguments(2, 3)]
    [Arguments(3, 5)]
    [Arguments(4, 1)]
    [Arguments(5, 3)]
    public async Task Sequence_ParserError_ReportsTheByteOffsetOfTheOffendingCharacter(
        int kind,
        int segment,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sequence = SequenceBuilder.Chunks(Bytes(kind, Broken), segment);
        using var reader = XmlSequenceReader.Create(sequence);
        var sink = StreamRuns.NewSink();

        var status = reader.Pump(ref sink);

        await Assert.That(status).IsEqualTo(XmlReadStatus.Error);
        var diagnostic = reader.Diagnostic!;
        await Assert.That(diagnostic.ByteOffset).IsEqualTo(Expected(kind, Broken, diagnostic.Position.CharOffset));
    }

    [Test]
    public async Task Stream_ErrorInTheFirstCharacter_CountsTheBomInTheOffset(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The BOM is three bytes and the char offset of the first character is zero.
        using var stream = new ChunkedReadStream([0xEF, 0xBB, 0xBF, (byte)'2'], _ => 1);
        using var reader = new XmlStreamReader<RecordingXmlSink>(stream, StreamRuns.NewSink(), null, 1);

        _ = await reader.ReadAsync(cancellationToken);

        await Assert.That(reader.Diagnostic!.Position.CharOffset).IsEqualTo(0L);
        await Assert.That(reader.Diagnostic!.ByteOffset).IsEqualTo(3L);
    }

    [Test]
    public async Task Stream_LongDocument_ReportsTheOffsetAfterManyChunks(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var xml = "<r>" + new string('é', 50) + "<a/>\r\n" + new string('x', 30_000) + "<2/></r>";
        using var stream = new ChunkedReadStream(Bytes(0, xml), _ => 997);
        using var reader = new XmlStreamReader<RecordingXmlSink>(stream, StreamRuns.NewSink(), null, 64);

        _ = await reader.ReadAsync(cancellationToken);

        var diagnostic = reader.Diagnostic!;
        await Assert.That(diagnostic.ByteOffset).IsEqualTo(Expected(0, xml, diagnostic.Position.CharOffset));
        await Assert.That(diagnostic.ByteOffset!.Value).IsGreaterThan(30_000L);
    }

    [Test]
    [Arguments(1)]
    [Arguments(3)]
    public async Task Stream_InvalidUtf8_KeepsTheExactDecoderOffset(int chunk, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = new ChunkedReadStream(WithInvalidByte(), _ => chunk);
        using var reader = new XmlStreamReader<RecordingXmlSink>(stream, StreamRuns.NewSink(), null, 4);

        var status = await reader.ReadAsync(CancellationToken.None);

        await Assert.That(status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(reader.Diagnostic!.Code).IsSameReferenceAs(XmlErrorCodes.XML4003);
        await Assert.That(reader.Diagnostic!.ByteOffset).IsEqualTo(5L);
    }

    [Test]
    public async Task Sequence_InvalidUtf8_KeepsTheExactDecoderOffset(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var reader = XmlSequenceReader.Create(SequenceBuilder.Chunks(WithInvalidByte(), 2));
        var sink = StreamRuns.NewSink();

        var status = reader.Pump(ref sink);

        await Assert.That(status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(reader.Diagnostic!.Code).IsSameReferenceAs(XmlErrorCodes.XML4003);
        await Assert.That(reader.Diagnostic!.ByteOffset).IsEqualTo(5L);
    }

    [Test]
    public async Task Span_InvalidUtf8_KeepsTheExactDecoderOffset(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var reader = XmlPipelineReader.Create(WithInvalidByte().AsSpan());
        var sink = StreamRuns.NewSink();

        var status = reader.Pump(ref sink);

        await Assert.That(status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(reader.Diagnostic!.ByteOffset).IsEqualTo(5L);
    }

    [Test]
    public async Task CharInput_HasNoByteOffset(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var span = XmlPipelineReader.Create(Broken.AsSpan());
        var sink = StreamRuns.NewSink();
        _ = span.Pump(ref sink);

        using var sequence = XmlSequenceReader.Create(new ReadOnlySequence<char>(Broken.AsMemory()));
        var sink2 = StreamRuns.NewSink();
        _ = sequence.Pump(ref sink2);

        await Assert.That(span.Diagnostic!.ByteOffset).IsNull();
        await Assert.That(sequence.Diagnostic!.ByteOffset).IsNull();
    }

    [Test]
    public async Task Stream_ErrorInsideEntityReplacementText_HasNoByteOffset(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var options = XmlReaderOptions.Default.WithDtdProcessing(true);
        var bytes = Encoding.UTF8.GetBytes("<!DOCTYPE r [<!ENTITY e \"<a><2/></a>\">]><r>&e;</r>");
        using var stream = new ChunkedReadStream(bytes, _ => 5);
        using var reader = new XmlStreamReader<RecordingXmlSink>(stream, StreamRuns.NewSink(options), options, 8);

        var status = await reader.ReadAsync(cancellationToken);

        await Assert.That(status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(reader.Diagnostic!.EntityDepth).IsGreaterThan(0);
        await Assert.That(reader.Diagnostic!.ByteOffset).IsNull();
    }

    // The oracle above shares the char offset with the code under test, so these check the raw bytes: CRLF and multi-byte
    // characters before the error must not skew the offset (the error is at the "<2" of the last line).
    [Test]
    [Arguments(0, 1)]
    [Arguments(0, 3)]
    [Arguments(1, 1000)]
    public async Task Stream_AfterCrlfAndMultiByteText_PointsAtTheMarkupThatFailed(
        int kind,
        int chunk,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var bytes = Bytes(kind, "<r>é\r\n€\r\n</r>\r\n<2/>");
        using var stream = new ChunkedReadStream(bytes, _ => chunk);
        using var reader = new XmlStreamReader<RecordingXmlSink>(stream, StreamRuns.NewSink(), null, 2);

        _ = await reader.ReadAsync(cancellationToken);

        var offset = (int)reader.Diagnostic!.ByteOffset!.Value;
        await Assert.That(bytes[offset] == (byte)'<' || bytes[offset] == (byte)'2').IsTrue();
        await Assert.That(offset).IsGreaterThanOrEqualTo(bytes.Length - 4);
    }

    [Test]
    public async Task Span_ParserError_ReportsTheByteOffsetForEveryEncoding(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var kind = 0; kind <= 5; kind++)
        {
            using var reader = XmlPipelineReader.Create(Bytes(kind, Broken).AsSpan());
            var sink = StreamRuns.NewSink();

            _ = reader.Pump(ref sink);

            var diagnostic = reader.Diagnostic!;
            await Assert.That(diagnostic.ByteOffset).IsEqualTo(Expected(kind, Broken, diagnostic.Position.CharOffset));
        }
    }

    [Test]
    public async Task SingleSegmentSequence_ParserError_MatchesTheMultiSegmentOffset(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var bytes = Bytes(1, Broken);
        using var single = XmlSequenceReader.Create(SequenceBuilder.Whole(bytes));
        using var multi = XmlSequenceReader.Create(SequenceBuilder.Chunks(bytes, 4));
        var sink1 = StreamRuns.NewSink();
        var sink2 = StreamRuns.NewSink();

        _ = single.Pump(ref sink1);
        _ = multi.Pump(ref sink2);

        await Assert.That(single.Diagnostic!.ByteOffset).IsNotNull();
        await Assert.That(single.Diagnostic!.ByteOffset).IsEqualTo(multi.Diagnostic!.ByteOffset);
    }

    // The window that makes the offsets possible must cost nothing per chunk on the success path: many small reads allocate
    // the same as a few large ones, apart from what the test stream itself allocates per read.
    [Test]
    public async Task Stream_HappyPath_AllocationDoesNotGrowWithTheNumberOfChunks(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var xml = "<root>" + string.Concat(Enumerable.Repeat("<item a=\"é\">text €</item>\n", 400)) + "</root>";
        var bytes = Bytes(0, xml);

        // The test stream allocates per read, so its own cost is measured by draining it and taken off.
        var few = AllocationAssert.Measure(() => CountEvents(bytes, 8192), warmups: 20, repeats: 10);
        var many = AllocationAssert.Measure(() => CountEvents(bytes, 64), warmups: 20, repeats: 10);
        var drainFew = AllocationAssert.Measure(() => Drain(bytes, 8192), warmups: 20, repeats: 10);
        var drainMany = AllocationAssert.Measure(() => Drain(bytes, 64), warmups: 20, repeats: 10);

        await Assert.That(CountEvents(bytes, 64)).IsGreaterThan(0);
        await Assert.That(many - drainMany).IsLessThanOrEqualTo(few - drainFew + 2048);
    }

    private static readonly byte[] Scratch = new byte[8192];

    private static void Drain(byte[] bytes, int chunk)
    {
        using var stream = new ChunkedReadStream(bytes, _ => chunk);
        var buffer = Scratch.AsMemory(0, chunk);
#pragma warning disable VSTHRD002 // The allocation meter needs a synchronous action; the test stream completes synchronously.
        while (stream.ReadAsync(buffer, CancellationToken.None).AsTask().GetAwaiter().GetResult() > 0) { }
#pragma warning restore VSTHRD002
    }

    private static int CountEvents(byte[] bytes, int chunk)
    {
        using var stream = new ChunkedReadStream(bytes, _ => chunk);
        using var reader = new XmlStreamReader<CountingStructSink>(
            stream,
            new CountingStructSink(new SpanInterningNameTable(1_000))
        );
#pragma warning disable VSTHRD002 // The allocation meter needs a synchronous action; the test stream completes synchronously.
        var status = reader.ReadAsync().AsTask().GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
        return status == XmlReadStatus.Completed ? reader.Sink.Count : -1;
    }

    private static (byte[] Bytes, XmlReaderOptions Options) HookDocument()
    {
        var latin = Encoding.Latin1;
        var options = XmlReaderOptions.Default.WithEncodingResolver(_ => latin);
        return (latin.GetBytes("<?xml version=\"1.0\" encoding=\"x-hook\"?><r>é<2/></r>"), options);
    }

    [Test]
    public async Task HookResolvedEncoding_ReportsNoByteOffsetOnStreamAndSequence(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var (bytes, options) = HookDocument();
        using var stream = new ChunkedReadStream(bytes, _ => 3);
        using var streamReader = new XmlStreamReader<RecordingXmlSink>(stream, StreamRuns.NewSink(options), options, 8);
        var streamStatus = await streamReader.ReadAsync(cancellationToken);

        using var sequenceReader = XmlSequenceReader.Create(SequenceBuilder.Chunks(bytes, 4), options);
        var sink = StreamRuns.NewSink(options);
        var sequenceStatus = sequenceReader.Pump(ref sink);

        await Assert.That(streamStatus).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(streamReader.Diagnostic!.ByteOffset).IsNull();
        await Assert.That(sequenceStatus).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(sequenceReader.Diagnostic!.ByteOffset).IsNull();
    }

    [Test]
    public async Task Span_ShiftJisAndHookEncodings_ReportNoByteOffset(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var (hookBytes, options) = HookDocument();
        using var hook = XmlPipelineReader.Create(hookBytes.AsSpan(), options);
        var sink1 = StreamRuns.NewSink(options);
        _ = hook.Pump(ref sink1);

        using var shiftJis = XmlPipelineReader.Create(
            Encoding.ASCII.GetBytes("<?xml version=\"1.0\" encoding=\"Shift_JIS\"?><r><2/></r>").AsSpan()
        );
        var sink2 = StreamRuns.NewSink();
        _ = shiftJis.Pump(ref sink2);

        await Assert.That(hook.Diagnostic!.ByteOffset).IsNull();
        await Assert.That(shiftJis.Diagnostic!.ByteOffset).IsNull();
    }

    [Test]
    public async Task EncodingMismatchInTheHead_ReportsADecoderErrorOnEveryByteInput(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // A UTF-8 BOM with a UTF-16 declaration fails before any chunk is recorded.
        byte[] bytes = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"UTF-16\"?><r/>")];
        using var stream = new ChunkedReadStream(bytes, _ => 2);
        using var streamReader = new XmlStreamReader<RecordingXmlSink>(stream, StreamRuns.NewSink(), null, 8);
        var streamStatus = await streamReader.ReadAsync(cancellationToken);

        using var sequenceReader = XmlSequenceReader.Create(SequenceBuilder.Chunks(bytes, 3));
        var sink = StreamRuns.NewSink();
        var sequenceStatus = sequenceReader.Pump(ref sink);

        await Assert.That(streamStatus).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(streamReader.Diagnostic!.Code).IsNotNull();
        await Assert.That(sequenceStatus).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(sequenceReader.Diagnostic!.Code).IsNotNull();
    }

    [Test]
    public async Task Constructors_SetTheByteOffset(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var position = new XmlPosition(1, 2, 3);

        await Assert.That(new XmlDiagnostic(XmlErrorCodes.XML4003, position).ByteOffset).IsNull();
        await Assert.That(new XmlDiagnostic(XmlErrorCodes.XML4003, position, 1, "e").ByteOffset).IsNull();
        await Assert.That(new XmlDiagnostic(XmlErrorCodes.XML4003, position, 42L).ByteOffset).IsEqualTo(42L);
        await Assert.That(new XmlDiagnostic(XmlErrorCodes.XML4003, position, (long?)null).ByteOffset).IsNull();
        await Assert.That(() => new XmlDiagnostic(null!, position, 1L)).Throws<ArgumentNullException>();
    }
}
