namespace NetEvolve.Schemas.Xml.Tests.Unit.Writer;

using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Writer;
using static NetEvolve.Schemas.Xml.Tests.Unit.Writer.WriterHarness;

public class StreamBufferPoolingTests
{
    private static string Text()
    {
        var sb = new StringBuilder();
        for (var i = 0; i < 3000; i++)
        {
            _ = sb.Append("ab&<>cé€\U0001F600\r\n");
        }

        return sb.ToString();
    }

    private static void Script(XmlWriter w, string text)
    {
        w.Start("a", attrs: [new Att("v", text)]);
        w.Text(text, XmlTextKind.Text);
        w.End("a");
        w.EndDocument();
    }

    [Test]
    public async Task Stream_LargeOutputThenDispose_EqualsTheBufferWriterBytes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var text = Text();
        var expected = Bytes((w, _) => Script(w, text));
        using var target = new MemoryStream();
        var table = NewTable();
        using (var writer = new XmlWriter(target, table))
        {
            Script(writer, text);
            await writer.FlushAsync(cancellationToken);
        }

        await Assert.That(target.ToArray()).IsEquivalentTo(expected);
    }

    [Test]
    public async Task Stream_WritersInSequence_DoNotLeakBytesBetweenReusedBuffers(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var text = Text();
        var expected = Bytes((w, _) => Script(w, text));
        var small = Bytes((w, _) => Script(w, "x"));
        for (var i = 0; i < 3; i++)
        {
            using var target = new MemoryStream();
            using (var writer = new XmlWriter(target, NewTable()))
            {
                Script(writer, i == 1 ? "x" : text);
                await writer.FlushAsync(cancellationToken);
            }

            await Assert.That(target.ToArray()).IsEquivalentTo(i == 1 ? small : expected);
        }
    }

    [Test]
    public async Task StreamBuffer_GetMemoryAndGetSpan_GrowAndFlushTheWrittenBytes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var target = new MemoryStream();
        using var buffer = new StreamBuffer(target);
        var payload = new byte[5000];
        for (var i = 0; i < payload.Length; i++)
        {
            payload[i] = (byte)i;
        }

        payload.AsSpan(0, 10).CopyTo(buffer.GetMemory(10).Span);
        buffer.Advance(10);
        payload.AsSpan(10).CopyTo(buffer.GetSpan(payload.Length - 10));
        buffer.Advance(payload.Length - 10);
        await buffer.FlushAsync(cancellationToken);
        await buffer.FlushAsync(cancellationToken);

        await Assert.That(target.ToArray()).IsEquivalentTo(payload);
    }

    [Test]
    public async Task StreamBuffer_FlushAsync_WithCanceledToken_Throws()
    {
        using var target = new MemoryStream();
        using var buffer = new StreamBuffer(target);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.That(async () => await buffer.FlushAsync(cts.Token)).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Stream_DisposeTwice_IsHarmless(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var target = new MemoryStream();
        using var writer = new XmlWriter(target, NewTable());
        Script(writer, "x");
        await writer.FlushAsync(cancellationToken);
        writer.Dispose();
        writer.Dispose();

        await Assert.That(target.Length).IsGreaterThan(0);
    }

    [Test]
    public async Task Stream_DisposeDuringPendingFlush_StillDeliversTheBytes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var text = Text();
        var expected = Bytes((w, _) => Script(w, text));
        using var target = new GatedStream();
        using var writer = new XmlWriter(target, NewTable());
        Script(writer, text);
        var flush = writer.FlushAsync(cancellationToken);
        writer.Dispose();
        target.Release();
        await flush;

        await Assert.That(target.Captured()).IsEquivalentTo(expected);
    }

    [Test]
    public async Task Bytes_Utf16_DisposeAfterWriting_KeepsTheWrittenBytes()
    {
        var expected = Encoding.Unicode.GetBytes(Chars((w, _) => Script(w, "x")));
        var bytes = Bytes((w, _) => Script(w, "x"), encoding: XmlWriterEncoding.Utf16);

        await Assert.That(bytes).IsEquivalentTo(expected);
    }

    private sealed class GatedStream : Stream
    {
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private byte[] _captured = [];

        internal void Release() => _gate.SetResult();

        internal byte[] Captured() => _captured;

        public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
#pragma warning disable VSTHRD003 // The gate is the test's own controlled signal
            await _gate.Task;
#pragma warning restore VSTHRD003
            _captured = buffer.AsSpan(offset, count).ToArray();
        }

        public override async ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
#pragma warning disable VSTHRD003 // The gate is the test's own controlled signal
            await _gate.Task;
#pragma warning restore VSTHRD003
            _captured = buffer.ToArray();
        }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
