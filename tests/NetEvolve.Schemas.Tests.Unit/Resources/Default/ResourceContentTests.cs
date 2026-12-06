namespace NetEvolve.Schemas.Tests.Unit.Resources.Default;

using System;
using System.IO;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;

internal sealed class ResourceContentTests
{
    private static byte[] Pattern(int length)
    {
        var bytes = new byte[length];
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] = (byte)((i * 31) + 7);
        }

        return bytes;
    }

    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(8191)]
    [Arguments(8192)]
    [Arguments(8193)]
    [Arguments(100_000)]
    public async Task TryRead_SeekableStream_ReturnsIdenticalBytes(int length)
    {
        var data = Pattern(length);
        using var result = ResourceResult.Found(new MemoryStream(data));

        var ok = ResourceContent.TryRead(result, long.MaxValue, out var content);

        _ = await Assert.That(ok).IsTrue();
        _ = await Assert.That(content.ToArray().AsSpan().SequenceEqual(data)).IsTrue();
    }

    [Test]
    public async Task TryRead_SizeEqualsLimit_Succeeds()
    {
        var data = Pattern(5000);
        using var result = ResourceResult.Found(new MemoryStream(data));

        var ok = ResourceContent.TryRead(result, data.Length, out var content);

        _ = await Assert.That(ok).IsTrue();
        _ = await Assert.That(content.Length).IsEqualTo(data.Length);
    }

    [Test]
    public async Task TryRead_SizeExceedsLimitByOne_Fails()
    {
        using var result = ResourceResult.Found(new MemoryStream(Pattern(5001)));

        var ok = ResourceContent.TryRead(result, 5000, out var content);

        _ = await Assert.That(ok).IsFalse();
        _ = await Assert.That(content.Length).IsEqualTo(0);
    }

    [Test]
    public async Task TryRead_StreamPositionedInTheMiddle_ReadsTheRemainder()
    {
        var data = Pattern(20_000);
        var stream = new MemoryStream(data) { Position = 12_345 };
        using var result = ResourceResult.Found(stream);

        var ok = ResourceContent.TryRead(result, long.MaxValue, out var content);

        _ = await Assert.That(ok).IsTrue();
        _ = await Assert.That(content.ToArray().AsSpan().SequenceEqual(data.AsSpan(12_345))).IsTrue();
    }

    [Test]
    public async Task TryRead_NonSeekableStream_ReturnsIdenticalBytes()
    {
        var data = Pattern(30_000);
        using var probe = new ProbeStream(data, reportedLength: null, maxChunk: 4096);
        using var result = ResourceResult.Found(probe);

        var ok = ResourceContent.TryRead(result, long.MaxValue, out var content);

        _ = await Assert.That(ok).IsTrue();
        _ = await Assert.That(content.ToArray().AsSpan().SequenceEqual(data)).IsTrue();
    }

    [Test]
    public async Task TryRead_NonSeekableStreamOverLimit_Fails()
    {
        using var probe = new ProbeStream(Pattern(30_000), null, 4096);
        using var result = ResourceResult.Found(probe);

        var ok = ResourceContent.TryRead(result, 29_999, out _);

        _ = await Assert.That(ok).IsFalse();
    }

    [Test]
    public async Task TryRead_ReportedLengthTooLarge_ReturnsActualBytes()
    {
        var data = Pattern(10_000);
        using var probe = new ProbeStream(data, reportedLength: 50_000, maxChunk: 3000);
        using var result = ResourceResult.Found(probe);

        var ok = ResourceContent.TryRead(result, long.MaxValue, out var content);

        _ = await Assert.That(ok).IsTrue();
        _ = await Assert.That(content.ToArray().AsSpan().SequenceEqual(data)).IsTrue();
    }

    [Test]
    public async Task TryRead_ReportedLengthTooSmall_ReturnsAllBytes()
    {
        var data = Pattern(30_000);
        using var probe = new ProbeStream(data, reportedLength: 10_000, maxChunk: 3000);
        using var result = ResourceResult.Found(probe);

        var ok = ResourceContent.TryRead(result, long.MaxValue, out var content);

        _ = await Assert.That(ok).IsTrue();
        _ = await Assert.That(content.ToArray().AsSpan().SequenceEqual(data)).IsTrue();
    }

    [Test]
    public async Task TryRead_ProbeReadExceedsLimit_Fails()
    {
        using var probe = new ProbeStream(Pattern(30_000), 10_000, 3000);
        using var result = ResourceResult.Found(probe);

        var ok = ResourceContent.TryRead(result, 11_000, out var content);

        _ = await Assert.That(ok).IsFalse();
        _ = await Assert.That(content.Length).IsEqualTo(0);
    }

    [Test]
    public async Task TryRead_ReportedLengthTooSmallAndOverLimit_Fails()
    {
        using var probe = new ProbeStream(Pattern(30_000), 10_000, 3000);
        using var result = ResourceResult.Found(probe);

        var ok = ResourceContent.TryRead(result, 20_000, out _);

        _ = await Assert.That(ok).IsFalse();
    }

    [Test]
    public async Task TryRead_SeekableStream_NeedsFewReadCalls()
    {
        using var stream = new ProbeStream(Pattern(100_000), reportedLength: 100_000, maxChunk: int.MaxValue);
        using var result = ResourceResult.Found(stream);

        var ok = ResourceContent.TryRead(result, long.MaxValue, out var content);

        _ = await Assert.That(ok).IsTrue();
        _ = await Assert.That(content.Length).IsEqualTo(100_000);

        // One read for the exact-size array and one probe for the end of the stream.
        _ = await Assert.That(stream.ReadCalls).IsLessThanOrEqualTo(2);
    }

    /// <summary>A stream with a configurable Length and chunk size that counts its reads.</summary>
    private sealed class ProbeStream(byte[] data, long? reportedLength, int maxChunk) : Stream
    {
        private int _position;

        public int ReadCalls { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => reportedLength.HasValue;

        public override bool CanWrite => false;

        public override long Length => reportedLength ?? throw new NotSupportedException();

        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            ReadCalls++;
            var n = Math.Min(Math.Min(count, maxChunk), data.Length - _position);
            Buffer.BlockCopy(data, _position, buffer, offset, n);
            _position += n;
            return n;
        }

#if NET10_0_OR_GREATER
        public override int Read(Span<byte> buffer)
        {
            ReadCalls++;
            var n = Math.Min(Math.Min(buffer.Length, maxChunk), data.Length - _position);
            data.AsSpan(_position, n).CopyTo(buffer);
            _position += n;
            return n;
        }
#endif

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
