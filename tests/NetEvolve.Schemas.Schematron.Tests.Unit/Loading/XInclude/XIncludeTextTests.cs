namespace NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude;

using System;
using System.Text;
using NetEvolve.Schemas.Schematron.Loading;
using NetEvolve.Schemas.XPath.XInclude;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude.XIncludeFixture;

public class XIncludeTextTests
{
    private static Outcome RunText(byte[] bytes, string? encoding, string fallback = "")
    {
        var attributes = $" parse=\"text\"{(encoding is null ? string.Empty : $" encoding=\"{encoding}\"")}";
        return Run(Doc(Inc("t.txt", attributes, fallback)), new ByteResources().Add("file:///a/t.txt", bytes));
    }

    private static byte[] WithBom(byte[] bom, byte[] content)
    {
        var all = new byte[bom.Length + content.Length];
        bom.CopyTo(all, 0);
        content.CopyTo(all, bom.Length);
        return all;
    }

    [Test]
    public async Task Utf8_IsTheDefault_AndABomIsRemoved()
    {
        var plain = RunText(Encoding.UTF8.GetBytes("hé"), null);
        var bom = RunText(WithBom([0xEF, 0xBB, 0xBF], Encoding.UTF8.GetBytes("hé")), null);

        await Assert.That(plain.Text).IsEqualTo("<root>hé</root>");
        await Assert.That(bom.Text).IsEqualTo("<root>hé</root>");
    }

    [Test]
    public async Task Utf16Bom_SelectsTheByteOrder_WithoutAnEncodingAttribute()
    {
        var little = RunText(WithBom([0xFF, 0xFE], Encoding.Unicode.GetBytes("ab")), null);
        var big = RunText(WithBom([0xFE, 0xFF], Encoding.BigEndianUnicode.GetBytes("ab")), null);

        await Assert.That(little.Text).IsEqualTo("<root>ab</root>");
        await Assert.That(big.Text).IsEqualTo("<root>ab</root>");
    }

    [Test]
    public async Task Utf16WithoutBom_IsDetectedFromTheFirstCharacters_WithoutAnEncodingAttribute()
    {
        // XML appendix F: "<?" in UTF-16 shows the byte order even without a byte order mark.
        var little = RunText(Encoding.Unicode.GetBytes("<?xml version=\"1.0\"?>"), null);
        var big = RunText(Encoding.BigEndianUnicode.GetBytes("<?xml version=\"1.0\"?>"), null);

        await Assert.That(little.Ok).IsTrue();
        await Assert.That(big.Ok).IsTrue();
        await Assert.That(little.Text).IsEqualTo("<root><?xml version=\"1.0\"?></root>");
        await Assert.That(big.Text).IsEqualTo("<root><?xml version=\"1.0\"?></root>");
    }

    [Test]
    public async Task EncodingAttribute_Utf8_RemovesABom()
    {
        var outcome = RunText(WithBom([0xEF, 0xBB, 0xBF], Encoding.UTF8.GetBytes("x")), "UTF-8");

        await Assert.That(outcome.Text).IsEqualTo("<root>x</root>");
    }

    [Test]
    public async Task EncodingAttribute_Utf16_UsesTheBom_AndDefaultsToBigEndian()
    {
        var little = RunText(WithBom([0xFF, 0xFE], Encoding.Unicode.GetBytes("ab")), "utf-16");
        var big = RunText(WithBom([0xFE, 0xFF], Encoding.BigEndianUnicode.GetBytes("ab")), "utf-16");
        var none = RunText(Encoding.BigEndianUnicode.GetBytes("ab"), "utf-16");

        await Assert.That(little.Text).IsEqualTo("<root>ab</root>");
        await Assert.That(big.Text).IsEqualTo("<root>ab</root>");
        await Assert.That(none.Text).IsEqualTo("<root>ab</root>");
    }

    [Test]
    public async Task EncodingAttribute_Utf16Explicit_IgnoresNoBom()
    {
        var little = RunText(Encoding.Unicode.GetBytes("ab"), "utf-16le");
        var big = RunText(Encoding.BigEndianUnicode.GetBytes("ab"), "UTF-16BE");

        await Assert.That(little.Text).IsEqualTo("<root>ab</root>");
        await Assert.That(big.Text).IsEqualTo("<root>ab</root>");
    }

    [Test]
    public async Task EncodingAttribute_Latin1AndAscii_Decode()
    {
        var latin = RunText([0x68, 0xE9], "iso-8859-1");
        var ascii = RunText([0x68, 0x69], "us-ascii");

        await Assert.That(latin.Text).IsEqualTo("<root>hé</root>");
        await Assert.That(ascii.Text).IsEqualTo("<root>hi</root>");
    }

    [Test]
    public async Task SurrogatePair_IsAccepted()
    {
        var outcome = RunText(Encoding.UTF8.GetBytes("\U0001F600"), null);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root>\U0001F600</root>");
    }

    [Test]
    public async Task TabsAndLineBreaks_AreAccepted()
    {
        var outcome = RunText(Encoding.UTF8.GetBytes("a\tb\r\nc\n"), null);

        await Assert.That(outcome.Ok).IsTrue();
    }

    [Test]
    [Arguments(new byte[] { 0xFF, 0xFE, 0xFD }, null)]
    [Arguments(new byte[] { 0x61, 0x80 }, "us-ascii")]
    [Arguments(new byte[] { 0x61 }, "utf-16le")]
    public async Task UndecodableBytes_ReportModuleInvalid(byte[] bytes, string? encoding)
    {
        var outcome = RunText(bytes, encoding);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    [Arguments(new byte[] { 0x61, 0x01 })]
    [Arguments(new byte[] { 0x61, 0xEF, 0xBF, 0xBF })]
    [Arguments(new byte[] { 0x61, 0xEF, 0xBF, 0xBE })]
    public async Task CharactersNotAllowedInXml_ReportModuleInvalid(byte[] bytes)
    {
        var outcome = RunText(bytes, "utf-8");

        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    // "<?xml version='1.0'?>" in Cp037 (IBM037), the start of the W3C case harold-79.
    private static readonly byte[] Cp037Text =
    [
        0x4C,
        0x6F,
        0xA7,
        0x94,
        0x93,
        0x40,
        0xA5,
        0x85,
        0x99,
        0xA2,
        0x89,
        0x96,
        0x95,
        0x7E,
        0x7D,
        0xF1,
        0x4B,
        0xF0,
        0x7D,
        0x6F,
        0x6E,
    ];

    [Test]
    public async Task Cp037_IsDetectedFromTheFirstBytes_WithoutAnEncodingAttribute()
    {
        // XML appendix F: 4C 6F A7 94 is "<?xm" in EBCDIC.
        var outcome = RunText(Cp037Text, null);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root><?xml version='1.0'?></root>");
    }

    [Test]
    [Arguments("Cp037")]
    [Arguments("IBM037")]
    [Arguments("ebcdic-cp-us")]
    public async Task EncodingAttribute_Cp037Names_Decode(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var outcome = RunText([0xC8, 0x85, 0x93, 0x93, 0x96], name);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root>Hello</root>");
    }

    private static byte[] Ucs4(string order, params int[] units)
    {
        var bytes = new byte[units.Length * 4];
        for (var i = 0; i < units.Length; i++)
        {
            var u = units[i];
            byte[] b = [(byte)(u >> 24), (byte)(u >> 16), (byte)(u >> 8), (byte)u];
            // Octet order names say where the most significant octet goes: 1234, 4321, 2143, 3412.
            var map = order switch
            {
                "1234" => new[] { 0, 1, 2, 3 },
                "4321" => [3, 2, 1, 0],
                "2143" => [1, 0, 3, 2],
                _ => [2, 3, 0, 1],
            };
            for (var k = 0; k < 4; k++)
            {
                bytes[(i * 4) + k] = b[map[k]];
            }
        }

        return bytes;
    }

    [Test]
    [Arguments("1234", "UTF-32BE")]
    [Arguments("4321", "UTF-32LE")]
    [Arguments("1234", "UTF-32")]
    [Arguments("1234", "UCS-4")]
    [Arguments("4321", "iso-10646-ucs-4")]
    [Arguments("2143", "UCS-4")]
    [Arguments("3412", "UCS-4")]
    public async Task Ucs4_DecodesEveryOctetOrder(string order, string name)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(name);
        // The byte order mark is U+FEFF in the order of the data; UTF-32 and UCS-4 take the order from it.
        var explicitOrder =
            name.EndsWith("BE", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith("LE", StringComparison.OrdinalIgnoreCase);
        var bytes = explicitOrder ? Ucs4(order, 'a', 0xE9, 0x1F600) : Ucs4(order, 0xFEFF, 'a', 0xE9, 0x1F600);

        var outcome = RunText(bytes, name);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root>aé😀</root>");
    }

    [Test]
    [Arguments("1234")]
    [Arguments("4321")]
    [Arguments("2143")]
    [Arguments("3412")]
    public async Task Ucs4_IsDetectedFromTheByteOrderMark_AndFromTheFirstCharacters(string order)
    {
        ArgumentNullException.ThrowIfNull(order);
        var marked = RunText(Ucs4(order, 0xFEFF, 'a', 'b'), null);
        var unmarked = RunText(Ucs4(order, '<', '?', 'a'), null);

        await Assert.That(marked.Text).IsEqualTo("<root>ab</root>");
        await Assert.That(unmarked.Text).IsEqualTo("<root><?a</root>");
    }

    [Test]
    [Arguments("4321", "UTF-32")]
    [Arguments("2143", "UCS-4")]
    [Arguments("3412", "ISO-10646-UCS-4")]
    public async Task Ucs4_NamedWithoutMark_TakesTheOrderFromTheFirstCharacters(string order, string name)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(name);
        var outcome = RunText(Ucs4(order, '<', '?', 'a'), name);

        await Assert.That(outcome.Text).IsEqualTo("<root><?a</root>");
    }

    [Test]
    [Arguments("UTF-32BE", new byte[] { 0x00, 0x00, 0xD8, 0x00 })]
    [Arguments("UTF-32BE", new byte[] { 0x00, 0x11, 0x00, 0x00 })]
    [Arguments("UTF-32LE", new byte[] { 0x00, 0x00, 0x11, 0x00 })]
    [Arguments("UTF-32BE", new byte[] { 0x00, 0x00, 0x00, 0x61, 0x00 })]
    [Arguments("UTF-32BE", new byte[] { 0x00, 0x00, 0x00, 0x01 })]
    [Arguments("UCS-4", new byte[] { 0x00, 0x00, 0xFF, 0xFE, 0x00, 0x00, 0x00, 0xD8 })]
    public async Task Ucs4_InvalidUnits_ReportModuleInvalid(string name, byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(name);
        var outcome = RunText(bytes, name);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    public async Task Utf32Bom_IsNotTakenForUtf16()
    {
        // FF FE 00 00 starts like the UTF-16LE mark.
        var outcome = RunText(Ucs4("4321", 0xFEFF, 'x'), null);

        await Assert.That(outcome.Text).IsEqualTo("<root>x</root>");
    }

    [Test]
    [Arguments("ISO-8859-15", new byte[] { 0xA4, 0xA6, 0xA8, 0xB4, 0xB8, 0xBC, 0xBD, 0xBE, 0xE9 }, "€ŠšŽžŒœŸé")]
    [Arguments("windows-1252", new byte[] { 0x80, 0x82, 0x8A, 0x93, 0x94, 0x9F, 0xE9, 0x61 }, "€‚Š“”Ÿéa")]
    [Arguments("cp1252", new byte[] { 0x99 }, "™")]
    public async Task SingleByteEncodings_Decode(string name, byte[] bytes, string expected)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(expected);
        var outcome = RunText(bytes, name);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo($"<root>{expected}</root>");
    }

    [Test]
    [Arguments(0x81)]
    [Arguments(0x8D)]
    [Arguments(0x8F)]
    [Arguments(0x90)]
    [Arguments(0x9D)]
    public async Task Windows1252_UndefinedBytes_ReportModuleInvalid(int value)
    {
        var outcome = RunText([0x61, (byte)value], "windows-1252");

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    [Arguments("windows-1252")]
    [Arguments("iso-8859-15")]
    public async Task SingleByteEncodings_RejectControlCharacters(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var outcome = RunText([0x61, 0x01], name);

        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    public async Task UnsupportedEncoding_ReportsUnsupported()
    {
        var outcome = RunText([0x61], "shift_jis");

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.Unsupported);
    }

    [Test]
    public async Task UndecodableOrUnsupportedText_UsesTheFallback()
    {
        var bad = RunText([0xFF, 0xFE, 0xFD], null, Fallback("<f/>"));
        var unknown = RunText([0x61], "shift_jis", Fallback("<f/>"));

        await Assert.That(bad.Ok).IsTrue();
        await Assert.That(bad.Text).IsEqualTo("<root><f></f></root>");
        await Assert.That(unknown.Text).IsEqualTo("<root><f></f></root>");
    }

    [Test]
    public async Task TryDecode_ArrayBackedContent_IsNotCopiedBeforeDecoding()
    {
        const int Length = 1_000_000;
        var bytes = new byte[Length];
        Array.Fill(bytes, (byte)'a');
        var content = new ReadOnlyMemory<byte>(bytes);
        _ = XIncludeText.TryDecode(content, null, IncludeProblems.Codes, out _, out _);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var ok = XIncludeText.TryDecode(content, null, IncludeProblems.Codes, out var text, out _);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        await Assert.That(ok).IsTrue();
        await Assert.That(text.Length).IsEqualTo(Length);
        // The string needs 2 * Length bytes; a copy of the content would add another Length.
        await Assert.That(allocated).IsLessThan(2L * Length + Length / 2);
    }

    [Test]
    public async Task TryDecode_SlicedArrayContent_DecodesOnlyTheSlice()
    {
        var bytes = Encoding.UTF8.GetBytes("xx-héllo-yy");
        var content = new ReadOnlyMemory<byte>(bytes, 3, bytes.Length - 6);

        var ok = XIncludeText.TryDecode(content, null, IncludeProblems.Codes, out var text, out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(text).IsEqualTo("héllo");
    }

    [Test]
    public async Task TryDecode_ContentWithoutAnArray_IsDecodedThroughACopy()
    {
        using var manager = new NativeBytes(Encoding.UTF8.GetBytes("héllo"));

        var ok = XIncludeText.TryDecode(manager.Memory, null, IncludeProblems.Codes, out var text, out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(text).IsEqualTo("héllo");
    }

    [Test]
    [Arguments(null, true)]
    [Arguments("utf-8", true)]
    [Arguments("bogus", false)]
    public async Task TryDecode_EmptyContent_DecodesToAnEmptyTextOrReportsTheEncoding(string? encoding, bool decoded)
    {
        var ok = XIncludeText.TryDecode(
            ReadOnlyMemory<byte>.Empty,
            encoding,
            IncludeProblems.Codes,
            out var text,
            out var code
        );

        await Assert.That(ok).IsEqualTo(decoded);
        await Assert.That(text).IsEqualTo(string.Empty);
        await Assert.That(decoded || code == SchematronDiagnosticCodes.Unsupported).IsTrue();
    }

    private sealed class NativeBytes(byte[] bytes) : System.Buffers.MemoryManager<byte>
    {
        public override System.Memory<byte> Memory => base.Memory;

        public override System.Span<byte> GetSpan() => bytes;

        public override System.Buffers.MemoryHandle Pin(int elementIndex = 0) => throw new NotSupportedException();

        public override void Unpin() { }

        protected override void Dispose(bool disposing) { }
    }
}
