namespace NetEvolve.Schemas.Xml.Tests.Unit.Input.Decoding;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Decoding;
using NetEvolve.Schemas.Xml.Input.Stream;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;
using NetEvolve.Schemas.Xml.Text.NameTable;
using static DecodingTestHelper;

/// <summary>The embedded Shift_JIS decoder (#1699): declaration, sample, strictness, chunked input and the table.</summary>
public class ShiftJisEncodingTests
{
    private const string Sample = "日本語 ｶﾅ ABC １２３ ～ ① \\ ∵ ⅰ";

    private static readonly Encoding Runtime;

    static ShiftJisEncodingTests()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Runtime = Encoding.GetEncoding(932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    }

    private static string Document(string name, string content) =>
        $"<?xml version=\"1.0\" encoding=\"{name}\"?><a>{content}</a>";

    private static RecordingXmlSink NewSink() =>
        new(new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames));

    private static string TextOf(RecordingXmlSink sink) =>
        string.Concat(sink.Events.Where(e => e.Kind == XmlEventKind.Text).Select(e => e.Text));

    private static (XmlReadStatus Status, string Text, XmlErrorCode? Code) ReadBytes(byte[] bytes)
    {
        using var reader = XmlPipelineReader.Create(bytes.AsSpan(), null);
        var sink = NewSink();
        var status = reader.Pump(ref sink);
        return (status, TextOf(sink), reader.Diagnostic?.Code);
    }

    private static async Task<(XmlReadStatus Status, string Text, XmlErrorCode? Code)> ReadStream(
        byte[] bytes,
        int bufferSize,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = new MemoryStream(bytes);
        using var reader = new XmlStreamReader<RecordingXmlSink>(stream, NewSink(), null, bufferSize);
        var status = await reader.ReadAsync(cancellationToken);
        return (status, TextOf(reader.Sink), reader.Diagnostic?.Code);
    }

    [Test]
    [Arguments("Shift_JIS")]
    [Arguments("shift_jis")]
    [Arguments("Shift-JIS")]
    [Arguments("SJIS")]
    [Arguments("MS_Kanji")]
    [Arguments("csShiftJIS")]
    [Arguments("windows-31j")]
    [Arguments("csWindows31J")]
    public async Task Declaration_ShiftJisName_SelectsTheEncoding(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var bytes = Runtime.GetBytes(Document(name, "x"));
        XmlInputDecoder.TryCreate(Detect(bytes), out var decoder, out _);

        var confirmed = decoder!.TryConfirmEncoding(name.AsSpan(), out var error);

        await Assert.That(confirmed).IsTrue();
        await Assert.That(error.Code).IsNull();
        await Assert.That(decoder.Encoding.ToString()).IsEqualTo("ShiftJis");
    }

    [Test]
    public async Task Document_ShiftJis_DecodesSample(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = Runtime.GetBytes(Document("Shift_JIS", Sample));

        var fromBytes = ReadBytes(bytes);
        var fromStream = await ReadStream(bytes, 1, cancellationToken);

        await Assert.That(fromBytes.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(fromBytes.Text).IsEqualTo(Sample);
        await Assert.That(fromStream.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(fromStream.Text).IsEqualTo(Sample);
    }

    [Test]
    public async Task Document_ShiftJis_EveryChunkSizeDecodesTheSample(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = Runtime.GetBytes(Document("Shift_JIS", Sample));

        for (var size = 1; size <= 7; size++)
        {
            var read = await ReadStream(bytes, size, cancellationToken);

            await Assert.That(read.Text).IsEqualTo(Sample);
        }
    }

    [Test]
    public async Task Document_ShiftJis_EveryMappedCellMatchesTheRuntimeCodePage(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // The default fallback also decodes the cells that code page 932 maps for decoding only (such as the NEC row 13
        // duplicates); an unmapped cell comes back as a replacement character instead of an exception.
        var lenient = Encoding.GetEncoding(932);
        var expected = new StringBuilder();
        var bytes = new List<byte>(Encoding.ASCII.GetBytes("<?xml version=\"1.0\" encoding=\"Shift_JIS\"?><a>"));
        for (var lead = 0x81; lead <= 0xFC; lead++)
        {
            if (lead is > 0x9F and < 0xE0)
            {
                continue;
            }

            for (var trail = 0x40; trail <= 0xFC; trail++)
            {
                var text = lenient.GetString([(byte)lead, (byte)trail]);

                // A replacement character, a user-defined cell (private use area) or a cell that is not a single BMP character is not mapped.
                if (
                    text.Length != 1
                    || text[0] is '?' or >= (char)0xE000 and <= (char)0xF8FF
                    || (text[0] == '\u30FB' && (lead != 0x81 || trail != 0x45))
                )
                {
                    continue;
                }

                expected.Append(text);
                bytes.Add((byte)lead);
                bytes.Add((byte)trail);
            }
        }

        bytes.AddRange(Encoding.ASCII.GetBytes("</a>"));

        var read = ReadBytes([.. bytes]);

        await Assert.That(read.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(read.Text).IsEqualTo(expected.ToString());
    }

    [Test]
    public async Task Document_ShiftJis_EveryHalfWidthKatakana_Decodes()
    {
        var all = string.Concat(Enumerable.Range(0xFF61, 0x3F).Select(c => (char)c));
        var bytes = Runtime.GetBytes(Document("Shift_JIS", all));

        var read = ReadBytes(bytes);

        await Assert.That(read.Text).IsEqualTo(all);
    }

    [Test]
    [Arguments("81")]
    [Arguments("81 20")]
    [Arguments("81 7F")]
    [Arguments("81 FD")]
    [Arguments("80")]
    [Arguments("A0")]
    [Arguments("FD")]
    [Arguments("FE")]
    [Arguments("FF")]
    [Arguments("F0 40")]
    [Arguments("FC FC")]
    [Arguments("85 40")]
    [Arguments("EB 40")]
    [Arguments("E0")]
    public async Task Document_ShiftJisMalformedBytes_IsXml4003(string hex, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(hex);
        var head = Runtime.GetBytes("<?xml version=\"1.0\" encoding=\"Shift_JIS\"?><a>ok");
        byte[] bytes = [.. head, .. Hex(hex), .. "</a>"u8.ToArray()];

        var fromBytes = ReadBytes(bytes);
        var fromStream = await ReadStream(bytes, 2, cancellationToken);

        await Assert.That(fromBytes.Status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(fromBytes.Code).IsSameReferenceAs(XmlErrorCodes.XML4003);
        await Assert.That(fromStream.Status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(fromStream.Code).IsSameReferenceAs(XmlErrorCodes.XML4003);
    }

    [Test]
    public async Task Document_ShiftJisBytesDeclaredAsUtf8_AreMalformedUtf8()
    {
        // A UTF-8 declaration still selects UTF-8: 0x83 is a continuation byte there.
        byte[] bytes =
        [
            .. "<?xml version=\"1.0\" encoding=\"UTF-8\"?><a>"u8.ToArray(),
            0x83,
            0x41,
            .. "</a>"u8.ToArray(),
        ];

        var read = ReadBytes(bytes);

        await Assert.That(read.Code).IsSameReferenceAs(XmlErrorCodes.XML4003);
    }

    [Test]
    public async Task Document_ShiftJisHookStillResolvesOtherNames()
    {
        var options = XmlReaderOptions.Default.WithEncodingResolver(_ => Encoding.GetEncoding("shift_jis"));
        var bytes = Encoding.GetEncoding("shift_jis").GetBytes(Document("windows-1252", "日本"));
        using var reader = XmlPipelineReader.Create(bytes.AsSpan(), options);
        var sink = NewSink();

        var status = reader.Pump(ref sink);

        await Assert.That(status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(TextOf(sink)).IsEqualTo("日本");
    }
}
