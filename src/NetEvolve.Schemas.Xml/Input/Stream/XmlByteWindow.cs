namespace NetEvolve.Schemas.Xml.Input.Stream;

using System;
using System.Buffers;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Input.Decoding;

/// <summary>
/// Keeps the bytes of a stream that the parser has not consumed yet, with a checkpoint (byte offset, decoded character offset, decoder
/// state) after every decoded chunk, so a character offset can be mapped back to a byte offset when an error is reported.
/// </summary>
/// <remarks>
/// The success path copies each chunk into a pooled buffer and appends one checkpoint; nothing is allocated per chunk. The window drops
/// everything before the last checkpoint at or behind the consumed character offset, so it stays as small as the pending tail.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
internal struct XmlByteWindow : IDisposable
{
    [StructLayout(LayoutKind.Auto)]
    private readonly struct Checkpoint
    {
        internal Checkpoint(long offset, long chars, XmlDecoderState state)
        {
            Byte = offset;
            Char = chars;
            State = state;
        }

        internal long Byte { get; }

        internal long Char { get; }

        internal XmlDecoderState State { get; }
    }

    private ArrayPool<byte>? _pool;
    private byte[]? _bytes;
    private Checkpoint[]? _points;
    private int _length;
    private int _count;

    /// <summary>Starts the window at the first byte, with the state of the decoder before it decodes anything.</summary>
    internal void Begin(in XmlDecoderState initial, ArrayPool<byte> pool)
    {
        _pool = pool;
        _bytes = pool.Rent(256);
        _points = ArrayPool<Checkpoint>.Shared.Rent(16);
        _points[0] = new Checkpoint(0, 0, initial);
        _count = 1;
        _length = 0;
    }

    /// <summary>Records a decoded chunk.</summary>
    /// <param name="bytes">The bytes of the chunk.</param>
    /// <param name="decodedChars">The number of characters decoded from the first byte to the end of the chunk.</param>
    /// <param name="state">The decoder state after the chunk.</param>
    internal void Record(ReadOnlySpan<byte> bytes, long decodedChars, in XmlDecoderState state)
    {
        if (_bytes is null)
        {
            return;
        }

        if (_length + bytes.Length > _bytes.Length)
        {
            var grown = _pool!.Rent(Math.Max(_bytes.Length * 2, _length + bytes.Length));
            _bytes.AsSpan(0, _length).CopyTo(grown);
            _pool.Return(_bytes, clearArray: true);
            _bytes = grown;
        }

        bytes.CopyTo(_bytes.AsSpan(_length));
        _length += bytes.Length;
        if (_count == _points!.Length)
        {
            var grown = ArrayPool<Checkpoint>.Shared.Rent(_count * 2);
            Array.Copy(_points, grown, _count);
            ArrayPool<Checkpoint>.Shared.Return(_points);
            _points = grown;
        }

        _points[_count++] = new Checkpoint(_points[0].Byte + _length, decodedChars, state);
    }

    /// <summary>Drops the bytes in front of the last checkpoint at or behind the consumed character offset.</summary>
    /// <param name="consumedChars">The character offset the parser has consumed.</param>
    internal void Trim(long consumedChars)
    {
        if (_points is null)
        {
            return;
        }

        var keep = 0;
        while (keep + 1 < _count && _points[keep + 1].Char <= consumedChars)
        {
            keep++;
        }

        if (keep == 0)
        {
            return;
        }

        var drop = (int)(_points[keep].Byte - _points[0].Byte);
        _bytes.AsSpan(drop, _length - drop).CopyTo(_bytes);
        _length -= drop;
        Array.Copy(_points, keep, _points, 0, _count - keep);
        _count -= keep;
    }

    /// <summary>Maps a character offset to the byte offset of its first byte.</summary>
    /// <param name="decoder">The decoder of the stream; only its configuration is used.</param>
    /// <param name="targetChar">The character offset.</param>
    /// <returns>The byte offset, or <see langword="null"/> when it is not known.</returns>
    internal readonly long? Resolve(XmlInputDecoder? decoder, long targetChar)
    {
        if (_points is null || decoder is null)
        {
            return null;
        }

        var at = -1;
        for (var i = 0; i < _count && _points[i].Char <= targetChar; i++)
        {
            at = i;
        }

        if (at < 0)
        {
            return null;
        }

        var start = _points[at];
        var fork = decoder.Fork(start.State);
        if (fork is null)
        {
            return null;
        }

        var skip = (int)(start.Byte - _points[0].Byte);
        using var resolver = new XmlByteOffsetResolver(fork, start.Byte, start.Char, targetChar);
        _ = resolver.Push(_bytes.AsSpan(skip, _length - skip));
        return resolver.Offset;
    }

    /// <summary>Returns the buffers.</summary>
    public void Dispose()
    {
        if (_bytes is not null)
        {
            _pool!.Return(_bytes, clearArray: true);
            _bytes = null;
        }

        if (_points is not null)
        {
            ArrayPool<Checkpoint>.Shared.Return(_points);
            _points = null;
        }
    }
}
