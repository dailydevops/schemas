namespace NetEvolve.Schemas.Xsd.Tests.Unit.Chunked;

using System;
using System.Buffers;

/// <summary>A segment of a test sequence.</summary>
internal sealed class TestSegment<T> : ReadOnlySequenceSegment<T>
{
    internal TestSegment(ReadOnlyMemory<T> memory) => Memory = memory;

    internal TestSegment<T> Append(ReadOnlyMemory<T> memory)
    {
        var next = new TestSegment<T>(memory) { RunningIndex = RunningIndex + Memory.Length };
        Next = next;
        return next;
    }

    /// <summary>Splits a content at the given cut positions into a multi-segment sequence.</summary>
    internal static ReadOnlySequence<T> Split(T[] content, int[] cuts)
    {
        var start = 0;
        TestSegment<T>? first = null;
        TestSegment<T>? last = null;
        foreach (var cut in cuts)
        {
            var piece = content.AsMemory(start, cut - start);
            last = last is null ? (first = new TestSegment<T>(piece)) : last.Append(piece);
            start = cut;
        }

        var tail = content.AsMemory(start);
        last = last is null ? (first = new TestSegment<T>(tail)) : last.Append(tail);
        return new ReadOnlySequence<T>(first!, 0, last, last.Memory.Length);
    }
}
