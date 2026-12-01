namespace NetEvolve.Schemas.Xml.Writer;

using System;
using System.Buffers;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Buffers;

/// <summary>Collects bytes in memory and hands them to a stream with one <see cref="Stream.WriteAsync(byte[], int, int, CancellationToken)"/> per flush; it never writes synchronously.</summary>
#pragma warning disable CA2213 // The caller owns the stream; only the pooled buffer is released here.
internal sealed class StreamBuffer : IBufferWriter<byte>, IDisposable
{
    private readonly Stream _stream;
    private readonly PooledBuffer<byte> _buffer = new(1024);
    private bool _flushing;

    internal StreamBuffer(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _stream = stream;
    }

    public void Advance(int count) => _buffer.Advance(count);

    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        _buffer.EnsureCapacity(Math.Max(sizeHint, 1));
        return _buffer.GetFreeMemory();
    }

    public Span<byte> GetSpan(int sizeHint = 0)
    {
        _buffer.EnsureCapacity(Math.Max(sizeHint, 1));
        return _buffer.GetFreeSpan();
    }

    internal async Task FlushAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_buffer.Length == 0)
        {
            return;
        }

        _flushing = true;
        try
        {
#if NETSTANDARD2_0
            _ = MemoryMarshal.TryGetArray(_buffer.WrittenMemory, out var segment);
            await _stream
                .WriteAsync(segment.Array!, segment.Offset, segment.Count, cancellationToken)
                .ConfigureAwait(false);
#else
            await _stream.WriteAsync(_buffer.WrittenMemory, cancellationToken).ConfigureAwait(false);
#endif
            _buffer.Clear();
        }
        finally
        {
            _flushing = false;
        }
    }

    /// <summary>Returns the array to the pool; a write that is still pending keeps reading it, so it is left to the collector then.</summary>
    public void Dispose()
    {
        if (!_flushing)
        {
            _buffer.Dispose();
        }
    }
}
#pragma warning restore CA2213
