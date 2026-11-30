namespace NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude;

using System;
using System.Text;
using NetEvolve.Schemas.Schematron.Loading.XInclude;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude.XIncludeFixture;

public class XIncludeTextTests
{
    private static Outcome RunText(byte[] bytes, string? encoding, string fallback = "")
    {
        var attributes = " parse=\"text\"" + (encoding is null ? string.Empty : $" encoding=\"{encoding}\"");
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
        _ = XIncludeText.TryDecode(content, null, out _, out _);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var ok = XIncludeText.TryDecode(content, null, out var text, out _);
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

        var ok = XIncludeText.TryDecode(content, null, out var text, out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(text).IsEqualTo("héllo");
    }

    [Test]
    public async Task TryDecode_ContentWithoutAnArray_IsDecodedThroughACopy()
    {
        using var manager = new NativeBytes(Encoding.UTF8.GetBytes("héllo"));

        var ok = XIncludeText.TryDecode(manager.Memory, null, out var text, out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(text).IsEqualTo("héllo");
    }

    [Test]
    [Arguments(null, true)]
    [Arguments("utf-8", true)]
    [Arguments("bogus", false)]
    public async Task TryDecode_EmptyContent_DecodesToAnEmptyTextOrReportsTheEncoding(string? encoding, bool decoded)
    {
        var ok = XIncludeText.TryDecode(ReadOnlyMemory<byte>.Empty, encoding, out var text, out var code);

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
