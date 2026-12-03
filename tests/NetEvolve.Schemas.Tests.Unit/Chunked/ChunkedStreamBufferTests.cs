namespace NetEvolve.Schemas.Tests.Unit.Chunked;

using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using NetEvolve.Schemas.Formats;

public class ChunkedStreamBufferTests
{
    private static byte[] Pattern(int length)
    {
        var bytes = new byte[length];
        for (var i = 0; i < length; i++)
        {
            bytes[i] = (byte)((i * 7) % 251);
        }

        return bytes;
    }

    private static bool Fill(ChunkedStreamBuffer buffer, byte[] content, int readSize)
    {
        var position = 0;
        while (position < content.Length)
        {
            var count = Math.Min(Math.Min(readSize, buffer.Count), content.Length - position);
            Buffer.BlockCopy(content, position, buffer.Array, buffer.Offset, count);
            position += count;
            if (!buffer.Advance(count))
            {
                return false;
            }
        }

        return true;
    }

    private sealed record Snapshot(
        bool IsSingleSegment,
        long Length,
        string? SystemId,
        byte[] Bytes,
        int[] SegmentSizes
    );

    private static Snapshot Capture(StreamInputBuffer buffer, string? systemId)
    {
        var source = buffer.ToSource(systemId);
        var sizes = new List<int>();
        if (!source.IsSingleSegment)
        {
            foreach (var segment in source.ByteSequence)
            {
                sizes.Add(segment.Length);
            }
        }

        return new(
            source.IsSingleSegment,
            source.Length,
            source.SystemId,
            source.IsSingleSegment ? source.Bytes.ToArray() : source.ByteSequence.ToArray(),
            [.. sizes]
        );
    }

    [Test]
    [Arguments(0, 1)]
    [Arguments(1, 1)]
    [Arguments(63, 8)]
    [Arguments(64, 64)]
    [Arguments(65, 7)]
    [Arguments(192, 50)]
    [Arguments(448, 64)]
    [Arguments(500, 13)]
    [Arguments(1_000, 1_000)]
    [Arguments(10_000, 333)]
    public async Task Sequence_HoldsTheWrittenBytesInOrderAcrossSegments(
        int length,
        int readSize,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var content = Pattern(length);
        using var buffer = new ChunkedStreamBuffer(1_000_000, firstChunk: 64, maxChunk: 256);

        var accepted = Fill(buffer, content, readSize);
        var source = Capture(buffer, "urn:x");

        await Assert.That(accepted).IsTrue();
        await Assert.That(source.Length).IsEqualTo((long)length);
        await Assert.That(source.SystemId).IsEqualTo("urn:x");
        await Assert.That(source.Bytes).IsEquivalentTo(content);
        await Assert.That(source.IsSingleSegment).IsEqualTo(length <= 64);
    }

    [Test]
    public async Task Segments_GrowToTheMaximumAndNoFurther(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var content = Pattern(5_000);
        using var buffer = new ChunkedStreamBuffer(1_000_000, firstChunk: 64, maxChunk: 256);

        _ = Fill(buffer, content, 100);
        var sizes = Capture(buffer, null).SegmentSizes;

        await Assert.That(sizes.Length).IsGreaterThan(2);
        await Assert.That(sizes[0]).IsEqualTo(64);
        await Assert.That(sizes[1]).IsGreaterThanOrEqualTo(128);
        await Assert.That(sizes.Take(sizes.Length - 1).All(size => size >= 64)).IsTrue();
    }

    [Test]
    [Arguments(100, 100, true)]
    [Arguments(101, 100, false)]
    [Arguments(300, 100, false)]
    public async Task Advance_StopsOneByteAfterTheLimit(
        int length,
        int limit,
        bool accepted,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var buffer = new ChunkedStreamBuffer(limit, firstChunk: 16, maxChunk: 64);

        var result = Fill(buffer, Pattern(length), 10);

        await Assert.That(result).IsEqualTo(accepted);
    }

    [Test]
    public async Task Count_NeverAllowsMoreThanTheLimitPlusOneByte(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var buffer = new ChunkedStreamBuffer(20, firstChunk: 16, maxChunk: 64);

        _ = Fill(buffer, Pattern(16), 16);

        await Assert.That(buffer.Count).IsEqualTo(5);
    }

    [Test]
    public async Task Window_CoversTheFreePartOfTheLastSegment(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var buffer = new ChunkedStreamBuffer(1_000, firstChunk: 16, maxChunk: 64);

        await Assert.That(buffer.Window.Length).IsEqualTo(buffer.Count);
        await Assert.That(buffer.Offset).IsEqualTo(0);
    }

    [Test]
    public async Task Create_SelectsTheBufferByLimitAndLength(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var small = new MemoryStream(Pattern(100));
        using var large = new MemoryStream(Pattern(100));
        using var nonSeekable = new NonSeekableStream(Pattern(100));

        using var contiguousByLimit = StreamInputBuffer.Create(small, maxInputSize: 50, chunkedThreshold: 50);
        using var contiguousByLength = StreamInputBuffer.Create(small, maxInputSize: 1_000, chunkedThreshold: 100);
        using var chunkedByLength = StreamInputBuffer.Create(large, maxInputSize: 1_000, chunkedThreshold: 99);
        using var chunkedNonSeekable = StreamInputBuffer.Create(nonSeekable, maxInputSize: 1_000, chunkedThreshold: 99);
        using var contiguousNonSeekable = StreamInputBuffer.Create(nonSeekable, maxInputSize: 99, chunkedThreshold: 99);

        await Assert.That(contiguousByLimit).IsTypeOf<PooledStreamBuffer>();
        await Assert.That(contiguousByLength).IsTypeOf<PooledStreamBuffer>();
        await Assert.That(chunkedByLength).IsTypeOf<ChunkedStreamBuffer>();
        await Assert.That(chunkedNonSeekable).IsTypeOf<ChunkedStreamBuffer>();
        await Assert.That(contiguousNonSeekable).IsTypeOf<PooledStreamBuffer>();
    }

    [Test]
    public async Task Pooled_ToSource_IsTheContiguousContent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var content = Pattern(10);
        using var buffer = new PooledStreamBuffer(new MemoryStream(content), 100);
        Buffer.BlockCopy(content, 0, buffer.Array, buffer.Offset, 10);
        _ = buffer.Advance(10);

        var source = Capture(buffer, "urn:p");

        await Assert.That(source.IsSingleSegment).IsTrue();
        await Assert.That(source.Length).IsEqualTo(10L);
        await Assert.That(source.Bytes).IsEquivalentTo(content);
    }

    private sealed class NonSeekableStream(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }
}
