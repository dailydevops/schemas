namespace NetEvolve.Schemas.Formats;

using System;
using System.IO;

/// <summary>
/// The pooled buffer that the stream adapter reads into. The adapter owns the read loop and is written once; the buffer decides
/// whether the content ends up contiguous (the span core) or in pooled segments (the sequence core).
/// </summary>
internal abstract class StreamInputBuffer : IDisposable
{
    /// <summary>Gets the array that the next read writes into.</summary>
    internal abstract byte[] Array { get; }

    /// <summary>Gets the offset in <see cref="Array"/> where the next read writes.</summary>
    internal abstract int Offset { get; }

    /// <summary>Gets the number of bytes the next read may fill.</summary>
    internal abstract int Count { get; }

    /// <summary>Gets the memory that the next read may fill.</summary>
    internal Memory<byte> Window => new(Array, Offset, Count);

    /// <summary>Records a read; returns <see langword="false"/> when the content exceeds <c>MaxInputSize</c>.</summary>
    /// <param name="read">The number of bytes that were read.</param>
    /// <returns><see langword="false"/> when the limit is exceeded.</returns>
    internal abstract bool Advance(int read);

    /// <summary>Creates the input of the format core over the content that was read.</summary>
    /// <param name="systemId">The system identifier of the document.</param>
    /// <returns>The input; it is valid until the buffer is disposed.</returns>
    internal abstract DocumentSource ToSource(string? systemId);

    /// <summary>Selects the buffer for a stream.</summary>
    /// <param name="stream">The stream.</param>
    /// <param name="maxInputSize">The limit in bytes.</param>
    /// <param name="chunkedThreshold">The content size above which the content is held in segments.</param>
    /// <returns>A chunked buffer when the limit and the length of the stream can exceed the threshold, a contiguous one otherwise.</returns>
    internal static StreamInputBuffer Create(Stream stream, long maxInputSize, long chunkedThreshold) =>
        maxInputSize > chunkedThreshold && (!stream.CanSeek || stream.Length - stream.Position > chunkedThreshold)
            ? new ChunkedStreamBuffer(maxInputSize)
            : new PooledStreamBuffer(stream, maxInputSize);

    public abstract void Dispose();
}
