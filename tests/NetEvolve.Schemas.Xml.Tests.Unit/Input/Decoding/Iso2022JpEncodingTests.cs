namespace NetEvolve.Schemas.Xml.Tests.Unit.Input.Decoding;

using System;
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

/// <summary>The embedded ISO-2022-JP decoder (#1701): declaration, sample, strictness, chunked input and the table.</summary>
public class Iso2022JpEncodingTests
{
    private const string Sample = "日本語 ABC １２３ ～";

    private static readonly Encoding Runtime;

    static Iso2022JpEncodingTests()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Runtime = Encoding.GetEncoding(50220, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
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
    [Arguments("ISO-2022-JP")]
    [Arguments("iso-2022-jp")]
    [Arguments("csISO2022JP")]
    public async Task Declaration_Iso2022JpName_SelectsTheEncoding(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var bytes = Runtime.GetBytes(Document(name, "x"));
        XmlInputDecoder.TryCreate(Detect(bytes), out var decoder, out _);

        var confirmed = decoder!.TryConfirmEncoding(name.AsSpan(), out var error);

        await Assert.That(confirmed).IsTrue();
        await Assert.That(error.Code).IsNull();
        await Assert.That(decoder.Encoding.ToString()).IsEqualTo("Iso2022Jp");
    }

    [Test]
    public async Task Document_Iso2022Jp_DecodesSample(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = Runtime.GetBytes(Document("ISO-2022-JP", Sample));

        var fromBytes = ReadBytes(bytes);
        var fromStream = await ReadStream(bytes, 1, cancellationToken);

        await Assert.That(fromBytes.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(fromBytes.Text).IsEqualTo(Sample);
        await Assert.That(fromStream.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(fromStream.Text).IsEqualTo(Sample);
    }

    [Test]
    public async Task Document_Iso2022Jp_EveryChunkSizeDecodesTheSample(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = Runtime.GetBytes(Document("ISO-2022-JP", Sample));

        for (var size = 1; size <= 7; size++)
        {
            var read = await ReadStream(bytes, size, cancellationToken);

            await Assert.That(read.Text).IsEqualTo(Sample);
        }
    }

    [Test]
    public async Task Document_Iso2022Jp_EveryMappedCellMatchesTheRuntimeCodePage(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var expected = new StringBuilder();
        var content = new System.Collections.Generic.List<byte>();
        for (var lead = 0x21; lead <= 0x7E; lead++)
        {
            // The runtime code page maps row 0x2A to half-width katakana, which RFC 1468 does not define; the decoder rejects it.
            if (lead == 0x2A)
            {
                continue;
            }

            for (var trail = 0x21; trail <= 0x7E; trail++)
            {
                string text;
                try
                {
                    text = Runtime.GetString([0x1B, 0x24, 0x42, (byte)lead, (byte)trail, 0x1B, 0x28, 0x42]);
                }
                catch (DecoderFallbackException)
                {
                    continue;
                }

                // Only characters that are XML Chars can be placed in content; the table holds no others.
                expected.Append(text);
                content.AddRange([0x1B, 0x24, 0x42, (byte)lead, (byte)trail, 0x1B, 0x28, 0x42]);
            }
        }

        byte[] bytes =
        [
            .. "<?xml version=\"1.0\" encoding=\"ISO-2022-JP\"?><a>"u8.ToArray(),
            .. content,
            .. "</a>"u8.ToArray(),
        ];

        var read = ReadBytes(bytes);

        await Assert.That(read.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(read.Text).IsEqualTo(expected.ToString());
    }

    [Test]
    public async Task Document_Iso2022Jp_EscapeSequences_SwitchTheCharacterSets()
    {
        // ESC $ @ (JIS C 6226-1978) selects the same table; ESC ( J selects JIS X 0201 Roman, where 0x5C and 0x7E differ.
        byte[] bytes =
        [
            .. "<?xml version=\"1.0\" encoding=\"ISO-2022-JP\"?><a>"u8.ToArray(),
            .. Hex("1B 24 40 30 21 1B 28 4A 5C 7E 41 1B 28 42 5C 7E"),
            .. "</a>"u8.ToArray(),
        ];

        var read = ReadBytes(bytes);

        await Assert.That(read.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(read.Text).IsEqualTo("亜¥‾A\\~");
    }

    [Test]
    [Arguments("1B 24 42 24")]
    [Arguments("1B 24 42 24 20")]
    [Arguments("1B 24 42 24 80")]
    [Arguments("1B 24 42 7F 21")]
    [Arguments("1B 24 42 29 21")]
    [Arguments("1B 24 42 1B 24 43")]
    [Arguments("1B")]
    [Arguments("1B 28")]
    [Arguments("1B 28 43")]
    [Arguments("1B 24")]
    [Arguments("1B 24 28 44")]
    [Arguments("1B 24 41")]
    [Arguments("0E")]
    [Arguments("0F")]
    [Arguments("80")]
    [Arguments("A4 A2")]
    [Arguments("FF")]
    public async Task Document_Iso2022JpMalformedBytes_IsXml4003(string hex, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(hex);
        var head = Runtime.GetBytes("<?xml version=\"1.0\" encoding=\"ISO-2022-JP\"?><a>ok");
        byte[] bytes = [.. head, .. Hex(hex), .. "</a>"u8.ToArray()];

        var fromBytes = ReadBytes(bytes);
        var fromStream = await ReadStream(bytes, 2, cancellationToken);

        await Assert.That(fromBytes.Status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(fromBytes.Code).IsSameReferenceAs(XmlErrorCodes.XML4003);
        await Assert.That(fromStream.Status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(fromStream.Code).IsSameReferenceAs(XmlErrorCodes.XML4003);
    }
}
