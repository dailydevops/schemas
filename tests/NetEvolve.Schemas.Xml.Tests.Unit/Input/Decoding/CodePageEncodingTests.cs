namespace NetEvolve.Schemas.Xml.Tests.Unit.Input.Decoding;

using System;
using System.Buffers;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Decoding;
using NetEvolve.Schemas.Xml.Input.Sequence;
using NetEvolve.Schemas.Xml.Input.Stream;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;
using NetEvolve.Schemas.Xml.Tests.Unit.Input.Sequence;
using NetEvolve.Schemas.Xml.Text.NameTable;
using static DecodingTestHelper;

/// <summary>Code page encodings (DEF-62): the embedded EBCDIC pages and the caller-supplied encoding hook.</summary>
public class CodePageEncodingTests
{
    private const string EbcdicText = "[]^|!é¢¬{}\\ $#@";

    static CodePageEncodingTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private static RecordingXmlSink NewSink() =>
        new(new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames));

    private static string TextOf(RecordingXmlSink sink) =>
        string.Concat(sink.Events.Where(e => e.Kind == XmlEventKind.Text).Select(e => e.Text));

    private static (XmlReadStatus Status, string Text, XmlErrorCode? Code) ReadBytes(
        byte[] bytes,
        XmlReaderOptions? options = null
    )
    {
        using var reader = XmlPipelineReader.Create(bytes.AsSpan(), options);
        var sink = NewSink();
        var status = reader.Pump(ref sink);
        return (status, TextOf(sink), reader.Diagnostic?.Code);
    }

    private static async Task<(XmlReadStatus Status, string Text, XmlErrorCode? Code)> ReadStream(
        byte[] bytes,
        int bufferSize,
        XmlReaderOptions? options,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = new MemoryStream(bytes);
        using var reader = new XmlStreamReader<RecordingXmlSink>(stream, NewSink(), options, bufferSize);
        var status = await reader.ReadAsync(cancellationToken);
        return (status, TextOf(reader.Sink), reader.Diagnostic?.Code);
    }

    private static byte[] Ebcdic(int codePage, string xml) => Encoding.GetEncoding(codePage).GetBytes(xml);

    private static string Document(string declaredName, string content) =>
        $"<?xml version=\"1.0\" encoding=\"{declaredName}\"?><a>{content}</a>";

    [Test]
    [Arguments(37)]
    [Arguments(500)]
    [Arguments(1047)]
    public async Task EbcdicTable_EveryByte_MatchesTheRuntimeCodePage(int codePage)
    {
        var runtime = Encoding.GetEncoding(codePage);
        var encoding = codePage switch
        {
            37 => XmlInputEncoding.Cp037,
            500 => XmlInputEncoding.Cp500,
            _ => XmlInputEncoding.Cp1047,
        };

        for (var b = 0; b < 256; b++)
        {
            await Assert.That(XmlEbcdicTables.Map(encoding, (byte)b)).IsEqualTo(runtime.GetString([(byte)b])[0]);
        }
    }

    [Test]
    [Arguments("IBM037", 37, "Cp037")]
    [Arguments("cp037", 37, "Cp037")]
    [Arguments("ebcdic-cp-us", 37, "Cp037")]
    [Arguments("IBM500", 500, "Cp500")]
    [Arguments("CP500", 500, "Cp500")]
    [Arguments("EBCDIC-CP-CH", 500, "Cp500")]
    [Arguments("IBM1047", 1047, "Cp1047")]
    [Arguments("cp1047", 1047, "Cp1047")]
    public async Task Declaration_EbcdicName_SelectsThePage(string name, int codePage, string expected)
    {
        ArgumentNullException.ThrowIfNull(name);
        var bytes = Ebcdic(codePage, Document(name, "x"));
        XmlInputDecoder.TryCreate(Detect(bytes), out var decoder, out _);

        var confirmed = decoder!.TryConfirmEncoding(name.AsSpan(), out var error);

        await Assert.That(confirmed).IsTrue();
        await Assert.That(error.Code).IsNull();
        await Assert.That(decoder.Encoding.ToString()).IsEqualTo(expected);
    }

    [Test]
    [Arguments("IBM037", 37)]
    [Arguments("cp037", 37)]
    [Arguments("ebcdic-cp-us", 37)]
    [Arguments("IBM500", 500)]
    [Arguments("cp500", 500)]
    [Arguments("IBM1047", 1047)]
    [Arguments("CP1047", 1047)]
    public async Task Document_Ebcdic_DecodesSample(string name, int codePage, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(name);
        var bytes = Ebcdic(codePage, Document(name, EbcdicText));

        var fromBytes = ReadBytes(bytes);
        var fromStream = await ReadStream(bytes, 1, null, cancellationToken);

        await Assert.That(fromBytes.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(fromBytes.Text).IsEqualTo(EbcdicText);
        await Assert.That(fromStream.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(fromStream.Text).IsEqualTo(EbcdicText);
    }

    [Test]
    public async Task Document_EbcdicWithoutDeclaration_IsXml4001(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = Ebcdic(37, "<?xml version=\"1.0\"?><a>x</a>");

        var fromBytes = ReadBytes(bytes);
        var fromStream = await ReadStream(bytes, 4, null, cancellationToken);

        await Assert.That(fromBytes.Status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(fromBytes.Code).IsSameReferenceAs(XmlErrorCodes.XML4001);
        await Assert.That(fromStream.Status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(fromStream.Code).IsSameReferenceAs(XmlErrorCodes.XML4001);
    }

    [Test]
    public async Task Document_EbcdicDeclaredAsUtf8_IsXml4002()
    {
        var bytes = Ebcdic(37, Document("UTF-8", "x"));

        var read = ReadBytes(bytes);

        await Assert.That(read.Code).IsSameReferenceAs(XmlErrorCodes.XML4002);
    }

    [Test]
    public async Task Document_AsciiCompatibleDeclaredAsEbcdic_IsXml4002()
    {
        var bytes = Encoding.UTF8.GetBytes(Document("IBM037", "x"));

        var read = ReadBytes(bytes);

        await Assert.That(read.Code).IsSameReferenceAs(XmlErrorCodes.XML4002);
    }

    [Test]
    public async Task Document_EbcdicWithUnknownName_IsXml4001()
    {
        var bytes = Ebcdic(37, Document("IBM273", "x"));

        var read = ReadBytes(bytes);

        await Assert.That(read.Code).IsSameReferenceAs(XmlErrorCodes.XML4001);
    }

    [Test]
    public async Task Document_EbcdicControlByte_IsXml0002()
    {
        // 0x01 is U+0001 in every embedded page: it decodes, and it is not an XML Char.
        byte[] content = [0xC1, 0x01, 0xC2];
        var head = Ebcdic(37, "<?xml version=\"1.0\" encoding=\"IBM037\"?><a>");
        var tail = Ebcdic(37, "</a>");

        var read = ReadBytes([.. head, .. content, .. tail]);

        await Assert.That(read.Status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(read.Code).IsSameReferenceAs(XmlErrorCodes.XML0002);
    }

    [Test]
    public async Task Document_EbcdicByteOfAnotherPage_IsPlacedByTheDeclaredPage()
    {
        // 0xBA is "[" in IBM037; the page that the declaration names decides.
        var head = Ebcdic(1047, Document("IBM1047", "")[..^4]);

        var read = ReadBytes([.. head, 0xBA, .. Ebcdic(1047, "</a>")]);

        await Assert.That(read.Text).IsEqualTo(Encoding.GetEncoding(1047).GetString([0xBA]));
    }

    public static (string Name, string Clr, string Text)[] HookEncodings() =>
        [
            ("Shift_JIS", "shift_jis", "日本語 ｶﾅ"),
            ("EUC-JP", "euc-jp", "日本語 ｶﾅ"),
            ("ISO-2022-JP", "iso-2022-jp", "日本語 abc"),
            ("windows-1252", "windows-1252", "café €"),
        ];

    [Test]
    [MethodDataSource(nameof(HookEncodings))]
    public async Task Hook_ResolvedName_DecodesSample(
        (string Name, string Clr, string Text) sample,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var encoding = Encoding.GetEncoding(sample.Clr);
        var bytes = encoding.GetBytes(Document(sample.Name, sample.Text));
        var asked = string.Empty;
        var options = XmlReaderOptions.Default.WithEncodingResolver(name =>
        {
            asked = name;
            return encoding;
        });

        var fromBytes = ReadBytes(bytes, options);
        var fromStream = await ReadStream(bytes, 1, options, cancellationToken);

        await Assert.That(fromBytes.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(fromBytes.Text).IsEqualTo(sample.Text);
        await Assert.That(fromStream.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(fromStream.Text).IsEqualTo(sample.Text);
        await Assert.That(asked).IsEqualTo(sample.Name);
    }

    [Test]
    [Arguments("Shift_JIS", "shift_jis")]
    [Arguments("EUC-JP", "euc-jp")]
    [Arguments("ISO-2022-JP", "iso-2022-jp")]
    [Arguments("windows-1252", "windows-1252")]
    public async Task Hook_Absent_KeepsXml4001(string name, string clr)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(clr);
        var bytes = Encoding.GetEncoding(clr).GetBytes(Document(name, "x"));

        var read = ReadBytes(bytes);

        await Assert.That(read.Code).IsSameReferenceAs(XmlErrorCodes.XML4001);
    }

    [Test]
    public async Task Hook_ReturningNull_KeepsXml4001()
    {
        var options = XmlReaderOptions.Default.WithEncodingResolver(_ => null);

        var read = ReadBytes(Encoding.ASCII.GetBytes(Document("Shift_JIS", "x")), options);

        await Assert.That(read.Code).IsSameReferenceAs(XmlErrorCodes.XML4001);
    }

    [Test]
    [Arguments("UTF-8")]
    [Arguments("utf-8")]
    [Arguments("US-ASCII")]
    [Arguments("ISO-8859-1")]
    [Arguments("IBM037")]
    public async Task Hook_BuiltInName_IsNotConsulted(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var calls = 0;
        var options = XmlReaderOptions.Default.WithEncodingResolver(_ =>
        {
            calls++;
            return Encoding.UTF8;
        });
        var bytes = name == "IBM037" ? Ebcdic(37, Document(name, "x")) : Encoding.ASCII.GetBytes(Document(name, "x"));

        var read = ReadBytes(bytes, options);

        await Assert.That(read.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(calls).IsEqualTo(0);
    }

    [Test]
    public async Task Hook_Utf16InputWithByteOrderMark_IsXml4002()
    {
        var calls = 0;
        var options = XmlReaderOptions.Default.WithEncodingResolver(_ =>
        {
            calls++;
            return Encoding.UTF8;
        });
        byte[] bytes = [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(Document("Shift_JIS", "x"))];

        var read = ReadBytes(bytes, options);

        await Assert.That(read.Code).IsSameReferenceAs(XmlErrorCodes.XML4002);
        await Assert.That(calls).IsEqualTo(1);
    }

    [Test]
    public async Task Hook_ForEbcdicInput_ResolvesTheName()
    {
        var ibm273 = Encoding.GetEncoding(20273);
        var options = XmlReaderOptions.Default.WithEncodingResolver(n => n == "IBM273" ? ibm273 : null);
        var bytes = ibm273.GetBytes(Document("IBM273", "§Ä"));

        var read = ReadBytes(bytes, options);

        await Assert.That(read.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(read.Text).IsEqualTo("§Ä");
    }

    [Test]
    [Arguments("Shift_JIS", "shift_jis", "81 20")]
    [Arguments("Shift_JIS", "shift_jis", "81")]
    [Arguments("EUC-JP", "euc-jp", "A4 20")]
    [Arguments("EUC-JP", "euc-jp", "A4")]
    [Arguments("ISO-2022-JP", "iso-2022-jp", "1B 24 42 46")]
    public async Task Hook_MalformedBytes_IsXml4003(
        string name,
        string clr,
        string hex,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(clr);
        ArgumentNullException.ThrowIfNull(hex);
        var encoding = Encoding.GetEncoding(clr);
        var options = XmlReaderOptions.Default.WithEncodingResolver(_ => encoding);
        var head = encoding.GetBytes($"<?xml version=\"1.0\" encoding=\"{name}\"?><a>ok");
        byte[] bytes = [.. head, .. Hex(hex)];

        var fromBytes = ReadBytes(bytes, options);
        var fromStream = await ReadStream(bytes, 2, options, cancellationToken);

        await Assert.That(fromBytes.Status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(fromBytes.Code).IsSameReferenceAs(XmlErrorCodes.XML4003);
        await Assert.That(fromStream.Status).IsEqualTo(XmlReadStatus.Error);
        await Assert.That(fromStream.Code).IsSameReferenceAs(XmlErrorCodes.XML4003);
    }

    [Test]
    public async Task Hook_EncodingWithReplacementFallback_StillRejectsMalformedBytes()
    {
        var lenient = Encoding.GetEncoding(
            "shift_jis",
            EncoderFallback.ReplacementFallback,
            DecoderFallback.ReplacementFallback
        );
        var options = XmlReaderOptions.Default.WithEncodingResolver(_ => lenient);
        byte[] bytes = [.. Encoding.ASCII.GetBytes(Document("Shift_JIS", "")[..^4]), 0x81, 0x20, .. "</a>"u8.ToArray()];

        var read = ReadBytes(bytes, options);

        await Assert.That(read.Code).IsSameReferenceAs(XmlErrorCodes.XML4003);
    }

    private static (XmlReadStatus Status, string Text, XmlErrorCode? Code) ReadSequence(
        byte[] bytes,
        XmlReaderOptions? options = null
    )
    {
        using var reader = XmlSequenceReader.Create(SequenceBuilder.Chunks(bytes, 3), options);
        var sink = NewSink();
        var status = reader.Pump(ref sink);
        return (status, TextOf(sink), reader.Diagnostic?.Code);
    }

    [Test]
    [Arguments("<?xml version=\"1.0\"?><a>x</a>", true)]
    [Arguments("<?xml version=\"1.0\"?><a>x</a>", false)]
    public async Task Document_EbcdicWithoutDeclaration_IsXml4001OnEveryPath(
        string xml,
        bool withHook,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = withHook ? XmlReaderOptions.Default.WithEncodingResolver(_ => Encoding.UTF8) : null;
        var bytes = Ebcdic(37, xml);

        var fromSequence = ReadSequence(bytes, options);
        var fromStream = await ReadStream(bytes, 1, options, cancellationToken);
        var fromBytes = ReadBytes(bytes, options);

        await Assert.That(fromSequence.Code).IsSameReferenceAs(XmlErrorCodes.XML4001);
        await Assert.That(fromStream.Code).IsSameReferenceAs(XmlErrorCodes.XML4001);
        await Assert.That(fromBytes.Code).IsSameReferenceAs(XmlErrorCodes.XML4001);
    }

    [Test]
    [Arguments("<?xml version=\"1.0\" encoding=\"UTF-8\" bogus?><a>x</a>")]
    [Arguments("<a>x</a>")]
    public async Task Document_NoValidDeclaration_KeepsTheDetectedEncodingOnEveryPath(
        string xml,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = Encoding.UTF8.GetBytes(xml);

        var fromSequence = ReadSequence(bytes);
        var fromStream = await ReadStream(bytes, 1, null, cancellationToken);
        var fromBytes = ReadBytes(bytes);

        await Assert.That(fromSequence.Status).IsEqualTo(fromBytes.Status);
        await Assert.That(fromStream.Status).IsEqualTo(fromBytes.Status);
        await Assert.That(fromSequence.Code).IsEqualTo(fromBytes.Code);
        await Assert.That(fromStream.Code).IsEqualTo(fromBytes.Code);
    }

    [Test]
    public async Task Hook_EveryPath_ResolvesTheName(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sjis = Encoding.GetEncoding("shift_jis");
        var options = XmlReaderOptions.Default.WithEncodingResolver(_ => sjis);
        var bytes = sjis.GetBytes(Document("Shift_JIS", "日本語"));

        var fromSequence = ReadSequence(bytes, options);

        await Assert.That(fromSequence.Text).IsEqualTo("日本語");
    }

    [Test]
    public async Task Decoder_CustomEncodingWithNonChar_IsXml0002WhenReported()
    {
        var detection = Detect(Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"X\"?>"));
        XmlInputDecoder.TryCreate(detection, out var decoder, out _, reportNonChar: true, resolver: _ => Encoding.UTF8);
        decoder!.TryConfirmEncoding("X".AsSpan(), out _);
        using var output = new NetEvolve.Schemas.Xml.Buffers.PooledBuffer<char>(16, ArrayPool<char>.Shared);

        var decoded = decoder.TryDecode("ab"u8, true, output, out var error);

        await Assert.That(decoded).IsFalse();
        await Assert.That(error.Code).IsSameReferenceAs(XmlErrorCodes.XML0002);
    }

    [Test]
    public async Task Options_EncodingResolver_IsNullByDefaultAndSetByTheCopy()
    {
        Func<string, Encoding?> hook = _ => null;

        var copy = XmlReaderOptions.Default.WithEncodingResolver(hook);

        await Assert.That(XmlReaderOptions.Default.EncodingResolver).IsNull();
        await Assert.That(copy.EncodingResolver).IsSameReferenceAs(hook);
        await Assert.That(copy.WithEncodingResolver(null).EncodingResolver).IsNull();
    }
}
