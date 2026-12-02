namespace NetEvolve.Schemas.Xml.Input.Decoding;

using System;
using NetEvolve.Schemas.Xml.Buffers;

/// <summary>
/// Maps a character offset of the decoded text back to the byte offset of its first byte by decoding the bytes again, one byte at a
/// time, from a captured decoder state. It runs only when an error is reported, so the success path pays nothing.
/// </summary>
/// <remarks>
/// The first byte of a character is the byte after the last byte that ended a character or that was consumed without one (a byte
/// order mark, an escape sequence), so a multi-byte sequence and a surrogate pair map to the first byte of the sequence.
/// </remarks>
internal sealed class XmlByteOffsetResolver : IDisposable
{
    private readonly XmlInputDecoder _decoder;
    private readonly PooledBuffer<char> _output = new(4);
    private readonly long _target;
    private long _seen;
    private long _index;
    private long _boundary;
    private bool _failed;

    /// <summary>Initializes a new instance of the <see cref="XmlByteOffsetResolver"/> class.</summary>
    /// <param name="decoder">A decoder that continues from the state at <paramref name="startByte"/>.</param>
    /// <param name="startByte">The offset of the first byte that is pushed.</param>
    /// <param name="startChar">The number of characters decoded before that byte.</param>
    /// <param name="targetChar">The character offset to map.</param>
    internal XmlByteOffsetResolver(XmlInputDecoder decoder, long startByte, long startChar, long targetChar)
    {
        _decoder = decoder;
        _index = startByte;
        _boundary = startByte - decoder.CarryCount;
        _seen = startChar;
        _target = targetChar;
    }

    /// <summary>Gets the byte offset, or <see langword="null"/> while it is not found or when the bytes do not decode.</summary>
    internal long? Offset { get; private set; }

    /// <summary>Decodes the next bytes.</summary>
    /// <param name="bytes">The bytes that follow the previous push.</param>
    /// <returns><see langword="true"/> when the search is over, found or not.</returns>
    internal bool Push(ReadOnlySpan<byte> bytes)
    {
        for (var i = 0; i < bytes.Length; i++)
        {
            _output.Clear();
            if (!_decoder.TryDecode(bytes.Slice(i, 1), false, _output, out _))
            {
                _failed = true;
                return true;
            }

            var emitted = _output.Length;
            if (emitted > 0)
            {
                if (_target < _seen + emitted)
                {
                    Offset = _boundary;
                    return true;
                }

                _seen += emitted;
            }

            _index++;
            if (_decoder.CarryCount == 0)
            {
                _boundary = _index;
            }
        }

        return _failed;
    }

    public void Dispose() => _output.Dispose();
}
