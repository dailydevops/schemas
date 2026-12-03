namespace NetEvolve.Schemas.Formats;

using System;
using System.Buffers;

/// <summary>
/// A growing list of pooled segments for the stream adapter: the content is never copied to a larger array, and it is not
/// bounded by the size of one array. It never holds more than <c>MaxInputSize + 1</c> bytes, so one extra byte proves a breach
/// without reading further. Every array is cleared when it goes back to the pool.
/// </summary>
internal sealed class ChunkedStreamBuffer : StreamInputBuffer
{
    internal const int DefaultFirstChunk = 64 * 1024;
    internal const int DefaultMaxChunk = 4 * 1024 * 1024;

    private readonly long _ceiling;
    private readonly int _maxChunk;
    private readonly Segment _first;
    private Segment _last;
    private long _total;

    internal ChunkedStreamBuffer(long maxInputSize, int firstChunk = DefaultFirstChunk, int maxChunk = DefaultMaxChunk)
    {
        _ceiling = maxInputSize + 1;
        _maxChunk = maxChunk;
        _first = new Segment(firstChunk, 0);
        _last = _first;
    }

    internal override byte[] Array => _last.Rented;

    internal override int Offset => _last.Used;

    internal override int Count => (int)Math.Min(_last.Rented.Length - _last.Used, _ceiling - _total);

    internal override bool Advance(int read)
    {
        _last.Append(read);
        _total += read;
        if (_total >= _ceiling)
        {
            return false;
        }

        if (_last.Used == _last.Rented.Length)
        {
            var next = new Segment((int)Math.Min((long)_last.Rented.Length * 2, _maxChunk), _total);
            _last.Next = next;
            _last = next;
        }

        return true;
    }

    internal override DocumentSource ToSource(string? systemId)
    {
        // A read that fills a segment exactly appends the next one; the sequence ends at the last segment that holds bytes.
        var end = _last;
        if (end.Used == 0 && !ReferenceEquals(end, _first))
        {
            end = _first;
            while (!ReferenceEquals(end.Next, _last))
            {
                end = (Segment)end.Next!;
            }
        }

        var sequence = new ReadOnlySequence<byte>(_first, 0, end, end.Used);
        return DocumentSource.Create(in sequence, systemId);
    }

    public override void Dispose()
    {
        for (var segment = _first; segment is not null; segment = segment.Next as Segment)
        {
            ArrayPool<byte>.Shared.Return(segment.Rented, clearArray: true);
        }
    }

    private sealed class Segment : ReadOnlySequenceSegment<byte>
    {
        internal Segment(int size, long runningIndex)
        {
            Rented = ArrayPool<byte>.Shared.Rent(size);
            RunningIndex = runningIndex;
            Memory = Rented.AsMemory(0, 0);
        }

        internal byte[] Rented { get; }

        internal int Used { get; private set; }

        internal new ReadOnlySequenceSegment<byte>? Next
        {
            get => base.Next;
            set => base.Next = value;
        }

        internal void Append(int read)
        {
            Used += read;
            Memory = Rented.AsMemory(0, Used);
        }
    }
}
