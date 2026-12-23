namespace NetEvolve.Schemas.Xml.Writer;

using System;
using System.Buffers;
using System.Runtime.InteropServices;

/// <summary>
/// Adapts a character buffer writer to a byte buffer writer, as UTF-8 or UTF-16 little endian. A high surrogate at the
/// end of one <see cref="Advance"/> is held back until the next one completes the pair.
/// </summary>
internal sealed class CharToByteWriter : IBufferWriter<char>
{
    private const int ScratchLength = 1024;
    private const char Replacement = '�';

    private readonly IBufferWriter<byte> _bytes;
    private readonly bool _utf16;
    private char[] _scratch = ArrayPool<char>.Shared.Rent(ScratchLength);
    private int _count;
    private char _high;

    internal CharToByteWriter(IBufferWriter<byte> bytes, bool utf16)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        _bytes = bytes;
        _utf16 = utf16;
    }

    /// <summary>Returns the scratch array to the pool; the adapter must not be used afterwards.</summary>
    internal void Dispose()
    {
        var scratch = _scratch;
        _scratch = [];
        _count = 0;
        if (scratch.Length > 0)
        {
            ArrayPool<char>.Shared.Return(scratch);
        }
    }

    internal bool IsDisposed => _scratch.Length == 0;

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_scratch.Length == 0, this);

    internal void WriteBom()
    {
        var span = _bytes.GetSpan(2);
        span[0] = 0xFF;
        span[1] = 0xFE;
        _bytes.Advance(2);
    }

    public Memory<char> GetMemory(int sizeHint = 0)
    {
        Flush();
        return _scratch;
    }

    public Span<char> GetSpan(int sizeHint = 0)
    {
        Flush();
        return _scratch;
    }

    public void Advance(int count)
    {
        _count = count;
        Flush();
    }

    /// <summary>Appends text without the round trip through <see cref="GetSpan"/> and <see cref="Advance"/>.</summary>
    /// <param name="text">The characters.</param>
    internal void Write(ReadOnlySpan<char> text)
    {
        // Almost every piece of markup fits the free part of the scratch buffer.
        if (text.Length <= _scratch.Length - _count)
        {
            text.CopyTo(new Span<char>(_scratch, _count, text.Length));
            _count += text.Length;
            return;
        }

        while (!text.IsEmpty)
        {
            var free = _scratch.Length - _count;
            if (free == 0)
            {
                ThrowIfDisposed();
                Flush();
                continue;
            }

            var count = Math.Min(free, text.Length);
            text.Slice(0, count).CopyTo(_scratch.AsSpan(_count));
            _count += count;
            text = text.Slice(count);
        }
    }

    /// <summary>Reserves room for a piece of markup, so that its parts are copied without a check for each.</summary>
    /// <param name="length">The number of characters the caller fills completely.</param>
    /// <param name="span">The reserved characters.</param>
    /// <returns><see langword="false"/> when the piece is longer than the scratch buffer, which also holds after disposal.</returns>
    internal bool TryReserve(int length, out Span<char> span)
    {
        if (length > _scratch.Length - _count)
        {
            if (length > _scratch.Length)
            {
                span = default;
                return false;
            }

            Flush();
        }

        span = new Span<char>(_scratch, _count, length);
        _count += length;
        return true;
    }

    /// <summary>Appends one character.</summary>
    /// <param name="c">The character.</param>
    internal void Write(char c)
    {
        if (_count == _scratch.Length)
        {
            ThrowIfDisposed();
            Flush();
        }

        _scratch[_count++] = c;
    }

    /// <summary>Encodes the characters collected so far into the byte buffer.</summary>
    internal void Flush()
    {
        ThrowIfDisposed();
        if (_count == 0)
        {
            return;
        }

        var chars = new ReadOnlySpan<char>(_scratch, 0, _count);
        _count = 0;
        if (_utf16)
        {
            EncodeUtf16(chars);
        }
        else
        {
            EncodeUtf8(chars);
        }
    }

    private void EncodeUtf16(ReadOnlySpan<char> chars)
    {
        var dest = _bytes.GetSpan(chars.Length * 2);
        CopyUtf16(chars, dest, BitConverter.IsLittleEndian);
        _bytes.Advance(chars.Length * 2);
    }

    private void EncodeUtf8(ReadOnlySpan<char> chars)
    {
        var dest = _bytes.GetSpan((chars.Length * 3) + 3);
        var written = 0;
        if (_high == 0)
        {
            // Plain ASCII dominates markup: copy the leading run without the surrogate bookkeeping.
#if NET
            _ = System.Text.Ascii.FromUtf16(chars, dest, out written);
#else
            written = CopyAsciiScalar(chars, dest);
#endif
        }

        for (var i = written; i < chars.Length; i++)
        {
            var current = chars[i];
            if (_high != 0)
            {
                if (char.IsLowSurrogate(current))
                {
                    written += Utf8(char.ConvertToUtf32(_high, current), dest.Slice(written));
                    _high = '\0';
                    continue;
                }

                written += Utf8(Replacement, dest.Slice(written));
                _high = '\0';
            }

            if (char.IsHighSurrogate(current))
            {
                _high = current;
            }
            else
            {
                written += Utf8(char.IsLowSurrogate(current) ? Replacement : current, dest.Slice(written));
            }
        }

        _bytes.Advance(written);
    }

    /// <summary>Copies the leading ASCII run one character at a time and returns its length.</summary>
    internal static int CopyAsciiScalar(ReadOnlySpan<char> chars, Span<byte> dest)
    {
        var written = 0;
        var ascii = dest.Slice(0, chars.Length);
        while (written < ascii.Length && chars[written] < 0x80)
        {
            ascii[written] = (byte)chars[written];
            written++;
        }

        return written;
    }

    /// <summary>Writes the characters as little-endian bytes: in bulk when the machine is little endian.</summary>
    internal static void CopyUtf16(ReadOnlySpan<char> chars, Span<byte> dest, bool littleEndian)
    {
        if (littleEndian)
        {
            MemoryMarshal.AsBytes(chars).CopyTo(dest);
        }
        else
        {
            CopyUtf16Scalar(chars, dest);
        }
    }

    /// <summary>Writes each character as two little-endian bytes, one character at a time.</summary>
    internal static void CopyUtf16Scalar(ReadOnlySpan<char> chars, Span<byte> dest)
    {
        for (var i = 0; i < chars.Length; i++)
        {
            dest[2 * i] = (byte)chars[i];
            dest[(2 * i) + 1] = (byte)(chars[i] >> 8);
        }
    }

    private static int Utf8(int codePoint, Span<byte> dest)
    {
        if (codePoint < 0x80)
        {
            dest[0] = (byte)codePoint;
            return 1;
        }

        if (codePoint < 0x800)
        {
            dest[0] = (byte)(0xC0 | (codePoint >> 6));
            dest[1] = (byte)(0x80 | (codePoint & 0x3F));
            return 2;
        }

        if (codePoint < 0x10000)
        {
            dest[0] = (byte)(0xE0 | (codePoint >> 12));
            dest[1] = (byte)(0x80 | ((codePoint >> 6) & 0x3F));
            dest[2] = (byte)(0x80 | (codePoint & 0x3F));
            return 3;
        }

        dest[0] = (byte)(0xF0 | (codePoint >> 18));
        dest[1] = (byte)(0x80 | ((codePoint >> 12) & 0x3F));
        dest[2] = (byte)(0x80 | ((codePoint >> 6) & 0x3F));
        dest[3] = (byte)(0x80 | (codePoint & 0x3F));
        return 4;
    }
}
