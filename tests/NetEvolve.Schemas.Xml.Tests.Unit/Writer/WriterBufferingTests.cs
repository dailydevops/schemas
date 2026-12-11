namespace NetEvolve.Schemas.Xml.Tests.Unit.Writer;

using System;
using System.Buffers;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Writer;
using static NetEvolve.Schemas.Xml.Tests.Unit.Writer.WriterHarness;

public class WriterBufferingTests
{
    // Longer than the adapter scratch buffer, with specials, non-ASCII and supplementary characters at every offset.
    private static string LongText()
    {
        var sb = new StringBuilder();
        for (var i = 0; i < 700; i++)
        {
            _ = sb.Append("ab&<>c\u00E9\u20AC\U0001F600\r\n\t\"M\u0100z");
        }

        return sb.ToString();
    }

    private static void Script(XmlWriter w, string text)
    {
        w.Start("a", attrs: [new Att("v", text)]);
        w.Text(text, XmlTextKind.Text);
        w.Text(text, XmlTextKind.CData);
        w.End("a");
        w.EndDocument();
    }

    [Test]
    public async Task Bytes_Utf8_EqualTheEncodedCharacterOutput_ForTextLongerThanTheScratchBuffer()
    {
        var text = LongText();
        var chars = Chars((w, _) => Script(w, text));
        var bytes = Bytes((w, _) => Script(w, text));

        await Assert.That(bytes).IsEquivalentTo(Encoding.UTF8.GetBytes(chars));
    }

    [Test]
    public async Task Bytes_Utf16_EqualTheEncodedCharacterOutput_ForTextLongerThanTheScratchBuffer()
    {
        var text = LongText();
        var chars = Chars((w, _) => Script(w, text));
        var bytes = Bytes((w, _) => Script(w, text), encoding: XmlWriterEncoding.Utf16);

        await Assert.That(bytes).IsEquivalentTo(Encoding.Unicode.GetBytes(chars));
    }

    [Test]
    public async Task Bytes_AreVisibleInTheDestination_AfterEndDocumentFlushAndDispose(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var table = NewTable();
        var buffer = new ArrayBufferWriter<byte>();
        var writer = new XmlWriter(buffer, table);

        writer.Start("a");
        writer.Start("b");
        writer.Text("t", XmlTextKind.Text);
        await writer.FlushAsync(cancellationToken);
        await Assert.That(Encoding.UTF8.GetString(buffer.WrittenSpan)).IsEqualTo("<a><b>t");
        writer.End("b");
        writer.End("a");
        writer.EndDocument();
        await Assert.That(Encoding.UTF8.GetString(buffer.WrittenSpan)).IsEqualTo("<a><b>t</b></a>");
        writer.Dispose();

        var other = new ArrayBufferWriter<byte>();
        var disposed = new XmlWriter(other, table);
        disposed.Start("x");
        disposed.Dispose();
        await Assert.That(Encoding.UTF8.GetString(other.WrittenSpan)).IsEqualTo("<x");
    }

    [Test]
    public async Task Names_AreValidatedOnEveryUse_AlsoWhenSymbolsAreNotCached()
    {
        var table = NewTable();
        var buffer = new ArrayBufferWriter<char>();
        using var writer = new XmlWriter(buffer, table);
        for (var i = 0; i < 5000; i++)
        {
            _ = table.Intern($"n{i}");
        }

        var late = N(table, "n4999", "", "urn:late");
        var bad = N(table, "1bad");
        writer.Start("r");
        for (var round = 0; round < 2; round++)
        {
            writer.StartElement(late, default);
            writer.Attribute(N(table, "n4999"), "x");
            writer.EndAttributes();
            writer.EndElement(late);
        }

        writer.End("r");
        writer.EndDocument();

        await Assert
            .That(buffer.WrittenSpan.ToString())
            .IsEqualTo("<r><n4999 xmlns=\"urn:late\" n4999=\"x\"/><n4999 xmlns=\"urn:late\" n4999=\"x\"/></r>");

        using var second = new XmlWriter(new ArrayBufferWriter<char>(), table);
        for (var round = 0; round < 3; round++)
        {
            await Assert.That(() => second.StartElement(bad, default)).Throws<XmlWriteException>();
        }
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task CharToByteWriter_Flush_EncodesAsciiRunsBeforeAndAfterNonAsciiCharacters(bool utf16)
    {
        var text = $"{new string('a', 300)}é{new string('b', 40)}\U0001F600{new string('c', 5)}\uD83D";
        var bytes = new ArrayBufferWriter<byte>();
        var adapter = new CharToByteWriter(bytes, utf16);
        adapter.Write(text.AsSpan());
        adapter.Flush();
        adapter.Write('x');
        adapter.Flush();

        // UTF-16 output keeps the code units as they are (a lone surrogate included); UTF-8 replaces it.
        var expected = utf16
            ? MemoryMarshal.AsBytes(($"{text}x").AsSpan()).ToArray()
            : Encoding.UTF8.GetBytes($"{text[..^1]}\uFFFDx");

        await Assert.That(bytes.WrittenSpan.ToArray()).IsEquivalentTo(expected);
    }

    [Test]
    public async Task CharToByteWriter_ScalarFallbacks_MatchTheBulkEncoding()
    {
        var text = "abc\u00E9def";
        var ascii = new byte[text.Length];
        var utf16 = new byte[text.Length * 2];

        var count = CharToByteWriter.CopyAsciiScalar(text.AsSpan(), ascii);
        CharToByteWriter.CopyUtf16Scalar(text.AsSpan(), utf16);

        var bulk = new byte[text.Length * 2];
        CharToByteWriter.CopyUtf16(text.AsSpan(), bulk, littleEndian: true);
        var scalar = new byte[text.Length * 2];
        CharToByteWriter.CopyUtf16(text.AsSpan(), scalar, littleEndian: false);

        await Assert.That(bulk).IsEquivalentTo(utf16);
        await Assert.That(scalar).IsEquivalentTo(utf16);
        await Assert.That(count).IsEqualTo(3);
        await Assert.That(utf16).IsEquivalentTo(MemoryMarshal.AsBytes(text.AsSpan()).ToArray());
    }

    [Test]
    public async Task CharToByteWriter_WriteCharacters_FlushesWhenTheScratchBufferIsFull()
    {
        var bytes = new ArrayBufferWriter<byte>();
        var adapter = new CharToByteWriter(bytes, utf16: false);
        for (var i = 0; i < 2500; i++)
        {
            adapter.Write('x');
        }

        adapter.Write(string.Empty.AsSpan());
        adapter.Flush();
        adapter.Flush();

        await Assert.That(bytes.WrittenCount).IsEqualTo(2500);
    }

    [Test]
    public async Task Names_BeyondTheInitialCache_AreWrittenAndNamespaceUrisWithInvalidCharactersAreRejected()
    {
        var table = NewTable();
        var buffer = new ArrayBufferWriter<char>();
        using var writer = new XmlWriter(buffer, table);
        writer.Start("r");
        var expected = new StringBuilder("<r>");
        for (var i = 0; i < 200; i++)
        {
            writer.Start($"e{i}");
            writer.End($"e{i}");
            _ = expected.Append("<e").Append(i).Append("/>");
        }

        writer.End("r");
        writer.EndDocument();

        await Assert.That(buffer.WrittenSpan.ToString()).IsEqualTo(expected.Append("</r>").ToString());

        using var other = new XmlWriter(new ArrayBufferWriter<char>(), table);
        await Assert.That(() => other.StartElement(N(table, "a", "", "urn:"), default)).Throws<XmlWriteException>();
    }

    [Test]
    [Timeout(30_000)]
    public async Task XmlWriter_WriteAfterDispose_ThrowsObjectDisposedException_InsteadOfLooping(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var table = NewTable();
        var writer = new XmlWriter(new ArrayBufferWriter<byte>(), table);
        writer.Dispose();

        // The faulty adapter spins forever, so the call runs on its own thread and is awaited with a limit.
        var call = Task.Run(() => Assert.Throws<ObjectDisposedException>(() => writer.Comment("x")), cancellationToken);
        var completed = await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(10), cancellationToken));

        await Assert.That(completed).IsSameReferenceAs(call);
    }

    [Test]
    [Arguments("span")]
    [Arguments("char")]
    [Arguments("memory")]
    [Arguments("span-buffer")]
    [Arguments("flush")]
    [Arguments("advance")]
    public async Task CharToByteWriter_UseAfterDispose_ThrowsObjectDisposedException(string member)
    {
        var adapter = new CharToByteWriter(new ArrayBufferWriter<byte>(), utf16: false);
        adapter.Dispose();

        var failure = Assert.Throws<ObjectDisposedException>(() =>
        {
            switch (member)
            {
                case "span":
                    adapter.Write("x".AsSpan());
                    break;
                case "char":
                    adapter.Write('x');
                    break;
                case "memory":
                    _ = adapter.GetMemory();
                    break;
                case "span-buffer":
                    _ = adapter.GetSpan();
                    break;
                case "advance":
                    adapter.Advance(1);
                    break;
                default:
                    adapter.Flush();
                    break;
            }
        });

        await Assert.That(failure.ObjectName).IsEqualTo(typeof(CharToByteWriter).FullName);
    }

    [Test]
    public async Task CharToByteWriter_DisposeTwice_IsHarmless()
    {
        var adapter = new CharToByteWriter(new ArrayBufferWriter<byte>(), utf16: false);

        adapter.Dispose();
        adapter.Dispose();

        await Assert.That(adapter).IsNotNull();
    }
}
