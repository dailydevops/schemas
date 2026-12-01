#pragma warning disable CA2213 // Approved shape (#926): the wrapper never owns the caller's stream, so it must not dispose it.

namespace NetEvolve.Schemas.Formats;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// A read-only view of a stream that hands out at most <c>maxInputSize + 1</c> bytes and then reports the end: the byte after the
/// limit proves a breach, which <see cref="IsExceeded"/> records, so a format that reads incrementally is bounded without
/// counting bytes itself. Closing the view leaves the stream open.
/// </summary>
internal sealed class LimitedReadStream : Stream
{
    private readonly Stream _inner;
    private readonly long _maxInputSize;
    private long _total;

    internal LimitedReadStream(Stream inner, long maxInputSize)
    {
        _inner = inner;
        _maxInputSize = maxInputSize;
    }

    /// <summary>Gets a value indicating whether the stream delivered more than <c>maxInputSize</c> bytes.</summary>
    internal bool IsExceeded => _total > _maxInputSize;

    public override bool CanRead => _inner.CanRead;

    public override bool CanSeek => _inner.CanSeek;

    public override bool CanWrite => false;

    public override long Length => _inner.Length;

    public override long Position
    {
        get => _inner.Position;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Count(_inner.Read(buffer, offset, Clamp(count)));

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

#if NETSTANDARD2_0
        return Count(await _inner.ReadAsync(buffer, offset, Clamp(count), cancellationToken).ConfigureAwait(false));
#else
        return Count(
            await _inner.ReadAsync(buffer.AsMemory(offset, Clamp(count)), cancellationToken).ConfigureAwait(false)
        );
#endif
    }

#if !NETSTANDARD2_0
    public override int Read(Span<byte> buffer) => Count(_inner.Read(buffer[..Clamp(buffer.Length)]));

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Count(await _inner.ReadAsync(buffer[..Clamp(buffer.Length)], cancellationToken).ConfigureAwait(false));
    }
#endif

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    // One byte past the limit is enough to prove a breach; nothing is read beyond it.
    private int Clamp(int count) => (int)Math.Min(count, Math.Max(0, _maxInputSize + 1 - _total));

    private int Count(int read)
    {
        _total += read;

        return read;
    }
}
