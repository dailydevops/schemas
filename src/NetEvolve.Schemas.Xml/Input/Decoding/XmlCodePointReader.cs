namespace NetEvolve.Schemas.Xml.Input.Decoding;

using System;

/// <summary>
/// Reads one code point from the start of a byte span. Strict: invalid input is never replaced. A scalar value that is
/// not a <c>Char</c> (production 2) is valid in the encoding and is returned; the parser reports it as <c>XML0002</c>, as
/// it does for characters (#712).
/// </summary>
internal static class XmlCodePointReader
{
    /// <summary>The outcome of one read.</summary>
    internal enum ReadStatus
    {
        /// <summary>A code point was read.</summary>
        Ok,

        /// <summary>The span ends inside a sequence that is valid so far.</summary>
        NeedMoreData,

        /// <summary>The sequence is malformed in the encoding, or its value is not a Unicode scalar value.</summary>
        Invalid,
    }

    /// <summary>Reads one code point.</summary>
    /// <param name="encoding">The encoding of the bytes.</param>
    /// <param name="source">The bytes, starting at the first byte of a sequence.</param>
    /// <param name="consumed">The number of bytes of the sequence when the status is <see cref="ReadStatus.Ok"/>.</param>
    /// <param name="codePoint">The code point when the status is <see cref="ReadStatus.Ok"/>.</param>
    /// <returns>The status. A malformed sequence is reported as soon as its prefix proves it, never later.</returns>
    internal static ReadStatus Read(
        XmlInputEncoding encoding,
        ReadOnlySpan<byte> source,
        out int consumed,
        out int codePoint
    )
    {
        var mode = 0;
        return Read(encoding, source, ref mode, out consumed, out codePoint);
    }

    /// <summary>Reads one code point of an encoding that may carry a shift state.</summary>
    /// <param name="encoding">The encoding of the bytes.</param>
    /// <param name="source">The bytes, starting at the first byte of a sequence.</param>
    /// <param name="mode">The shift state of ISO-2022-JP; updated only when the status is <see cref="ReadStatus.Ok"/>.</param>
    /// <param name="consumed">The number of bytes of the sequence when the status is <see cref="ReadStatus.Ok"/>.</param>
    /// <param name="codePoint">The code point when the status is <see cref="ReadStatus.Ok"/>; <c>-1</c> for an escape sequence that yields no character.</param>
    /// <returns>The status.</returns>
    internal static ReadStatus Read(
        XmlInputEncoding encoding,
        ReadOnlySpan<byte> source,
        ref int mode,
        out int consumed,
        out int codePoint
    )
    {
        consumed = 0;
        codePoint = 0;
        if (source.Length == 0)
        {
            return ReadStatus.NeedMoreData;
        }

        return encoding switch
        {
            XmlInputEncoding.Utf8 => ReadUtf8(source, out consumed, out codePoint),
            XmlInputEncoding.Utf16LittleEndian => ReadUtf16(source, true, out consumed, out codePoint),
            XmlInputEncoding.Utf16BigEndian => ReadUtf16(source, false, out consumed, out codePoint),
            XmlInputEncoding.Ucs4Order1234 => ReadUcs4(
                source,
                XmlInputEncoding.Ucs4Order1234,
                out consumed,
                out codePoint
            ),
            XmlInputEncoding.Ucs4Order4321 => ReadUcs4(
                source,
                XmlInputEncoding.Ucs4Order4321,
                out consumed,
                out codePoint
            ),
            XmlInputEncoding.Ucs4Order2143 => ReadUcs4(
                source,
                XmlInputEncoding.Ucs4Order2143,
                out consumed,
                out codePoint
            ),
            XmlInputEncoding.Ucs4Order3412 => ReadUcs4(
                source,
                XmlInputEncoding.Ucs4Order3412,
                out consumed,
                out codePoint
            ),
            XmlInputEncoding.UsAscii => ReadSingleByte(source, 0x7F, out consumed, out codePoint),
            XmlInputEncoding.Ebcdic or XmlInputEncoding.Cp037 or XmlInputEncoding.Cp500 or XmlInputEncoding.Cp1047 =>
                ReadEbcdic(encoding, source, out consumed, out codePoint),
            XmlInputEncoding.EucJp => ReadEucJp(source, out consumed, out codePoint),
            XmlInputEncoding.ShiftJis => ReadShiftJis(source, out consumed, out codePoint),
            XmlInputEncoding.Iso2022Jp => ReadIso2022Jp(source, ref mode, out consumed, out codePoint),
            _ => ReadSingleByte(source, 0xFF, out consumed, out codePoint),
        };
    }

    // EUC-JP code sets 0 (ASCII), 1 (JIS X 0208, two bytes) and 2 (half-width katakana behind 0x8E). Code set 3 (0x8F, JIS X 0212)
    // is not embedded and is malformed, like every other byte that starts no sequence.
    private static ReadStatus ReadEucJp(ReadOnlySpan<byte> source, out int consumed, out int codePoint)
    {
        consumed = 1;
        codePoint = source[0];
        if (codePoint < 0x80)
        {
            return ReadStatus.Ok;
        }

        var katakana = codePoint == 0x8E;
        if (!katakana && codePoint is < 0xA1 or > 0xFE)
        {
            return ReadStatus.Invalid;
        }

        if (source.Length < 2)
        {
            return ReadStatus.NeedMoreData;
        }

        var trail = source[1];
        if (katakana)
        {
            if (trail is < 0xA1 or > 0xDF)
            {
                return ReadStatus.Invalid;
            }

            consumed = 2;
            codePoint = 0xFF61 + (trail - 0xA1);
            return ReadStatus.Ok;
        }

        if (trail is < 0xA1 or > 0xFE || !XmlEucJpTables.TryMap(codePoint, trail, out var value))
        {
            return ReadStatus.Invalid;
        }

        consumed = 2;
        codePoint = value;
        return ReadStatus.Ok;
    }

    // Shift_JIS (code page 932): single bytes 0x00 to 0x7F (ASCII) and 0xA1 to 0xDF (half-width katakana), two-byte sequences
    // with a lead of 0x81 to 0x9F or 0xE0 to 0xFC. 0x80, 0xA0, 0xFD to 0xFF, the user-defined rows and unmapped cells are malformed.
    private static ReadStatus ReadShiftJis(ReadOnlySpan<byte> source, out int consumed, out int codePoint)
    {
        consumed = 1;
        codePoint = source[0];
        if (codePoint < 0x80)
        {
            return ReadStatus.Ok;
        }

        if (codePoint is >= 0xA1 and <= 0xDF)
        {
            codePoint += 0xFF61 - 0xA1;
            return ReadStatus.Ok;
        }

        if (codePoint is 0x80 or 0xA0 or > 0xFC)
        {
            return ReadStatus.Invalid;
        }

        if (source.Length < 2)
        {
            return ReadStatus.NeedMoreData;
        }

        var trail = source[1];
        if (trail is < 0x40 or 0x7F or > 0xFC || !XmlShiftJisTables.TryMap(codePoint, trail, out var value))
        {
            return ReadStatus.Invalid;
        }

        consumed = 2;
        codePoint = value;
        return ReadStatus.Ok;
    }

    // ISO-2022-JP (RFC 1468): 7-bit bytes, ASCII (ESC ( B), JIS X 0201 Roman (ESC ( J) and JIS X 0208 (ESC $ @, ESC $ B, mode 2,
    // mapped through the EUC-JP table). Controls below 0x21 are single characters in every mode; SO, SI and bytes from 0x80 are malformed.
    private static ReadStatus ReadIso2022Jp(
        ReadOnlySpan<byte> source,
        ref int mode,
        out int consumed,
        out int codePoint
    )
    {
        consumed = 1;
        codePoint = source[0];
        if (codePoint == 0x1B)
        {
            if (source.Length < 2)
            {
                return ReadStatus.NeedMoreData;
            }

            var intro = source[1];
            if (intro != (byte)'(' && intro != (byte)'$')
            {
                return ReadStatus.Invalid;
            }

            if (source.Length < 3)
            {
                return ReadStatus.NeedMoreData;
            }

            var final = source[2];
            var next =
                intro == (byte)'('
                    ? final switch
                    {
                        (byte)'B' => 0,
                        (byte)'J' => 1,
                        _ => -1,
                    }
                : final is (byte)'@' or (byte)'B' ? 2
                : -1;
            if (next < 0)
            {
                return ReadStatus.Invalid;
            }

            mode = next;
            consumed = 3;
            codePoint = -1;
            return ReadStatus.Ok;
        }

        if (codePoint is 0x0E or 0x0F or >= 0x80)
        {
            return ReadStatus.Invalid;
        }

        if (codePoint < 0x21 || (mode != 2 && codePoint == 0x7F))
        {
            return ReadStatus.Ok;
        }

        if (mode == 1)
        {
            codePoint = codePoint switch
            {
                0x5C => 0xA5,
                0x7E => 0x203E,
                _ => codePoint,
            };
            return ReadStatus.Ok;
        }

        if (mode == 0)
        {
            return ReadStatus.Ok;
        }

        if (codePoint == 0x7F)
        {
            return ReadStatus.Invalid;
        }

        if (source.Length < 2)
        {
            return ReadStatus.NeedMoreData;
        }

        var trail = source[1];
        if (trail is < 0x21 or > 0x7E || !XmlEucJpTables.TryMap(codePoint | 0x80, trail | 0x80, out var value))
        {
            return ReadStatus.Invalid;
        }

        consumed = 2;
        codePoint = value;
        return ReadStatus.Ok;
    }

    private static ReadStatus ReadSingleByte(ReadOnlySpan<byte> source, int max, out int consumed, out int codePoint)
    {
        consumed = 1;
        codePoint = source[0];
        return codePoint <= max ? ReadStatus.Ok : ReadStatus.Invalid;
    }

    private static ReadStatus ReadEbcdic(
        XmlInputEncoding encoding,
        ReadOnlySpan<byte> source,
        out int consumed,
        out int codePoint
    )
    {
        consumed = 1;
        codePoint = XmlEbcdicTables.Map(encoding, source[0]);
        return ReadStatus.Ok;
    }

    private static ReadStatus ReadUtf8(ReadOnlySpan<byte> source, out int consumed, out int codePoint)
    {
        consumed = 1;
        codePoint = source[0];
        if (codePoint < 0x80)
        {
            return ReadStatus.Ok;
        }

        // C0 and C1 are overlong leads, F5 and above exceed U+10FFFF, 80 to BF are continuation bytes.
        if (codePoint is < 0xC2 or > 0xF4)
        {
            return ReadStatus.Invalid;
        }

        var length =
            codePoint < 0xE0 ? 2
            : codePoint < 0xF0 ? 3
            : 4;

        // The second byte alone excludes overlong forms, encoded surrogates, and values above U+10FFFF.
        var lowest = codePoint switch
        {
            0xE0 => 0xA0,
            0xF0 => 0x90,
            _ => 0x80,
        };
        var highest = codePoint switch
        {
            0xED => 0x9F,
            0xF4 => 0x8F,
            _ => 0xBF,
        };

        var value = codePoint & (0x3F >> (length - 1));
        for (var i = 1; i < length; i++)
        {
            if (i >= source.Length)
            {
                return ReadStatus.NeedMoreData;
            }

            var next = source[i];
            if (next < lowest || next > highest)
            {
                return ReadStatus.Invalid;
            }

            value = (value << 6) | (next & 0x3F);
            lowest = 0x80;
            highest = 0xBF;
        }

        consumed = length;
        codePoint = value;
        return ReadStatus.Ok;
    }

    private static ReadStatus ReadUtf16(
        ReadOnlySpan<byte> source,
        bool littleEndian,
        out int consumed,
        out int codePoint
    )
    {
        consumed = 2;
        codePoint = 0;
        if (source.Length < 2)
        {
            return ReadStatus.NeedMoreData;
        }

        var unit = Unit16(source, littleEndian);
        if (unit is < 0xD800 or > 0xDFFF)
        {
            codePoint = unit;
            return ReadStatus.Ok;
        }

        if (unit >= 0xDC00)
        {
            return ReadStatus.Invalid;
        }

        if (source.Length < 4)
        {
            return ReadStatus.NeedMoreData;
        }

        var low = Unit16(source.Slice(2), littleEndian);
        if (low is < 0xDC00 or > 0xDFFF)
        {
            return ReadStatus.Invalid;
        }

        consumed = 4;
        codePoint = 0x10000 + ((unit - 0xD800) << 10) + (low - 0xDC00);
        return ReadStatus.Ok;
    }

    private static int Unit16(ReadOnlySpan<byte> source, bool littleEndian) =>
        littleEndian ? source[0] | (source[1] << 8) : (source[0] << 8) | source[1];

    private static ReadStatus ReadUcs4(
        ReadOnlySpan<byte> source,
        XmlInputEncoding order,
        out int consumed,
        out int codePoint
    )
    {
        consumed = 4;
        codePoint = 0;
        if (source.Length < 4)
        {
            return ReadStatus.NeedMoreData;
        }

        // The octets of the stream, named by their place in the big endian value (1 is the most significant).
        uint b0 = source[0],
            b1 = source[1],
            b2 = source[2],
            b3 = source[3];
        var value = order switch
        {
            XmlInputEncoding.Ucs4Order1234 => (b0 << 24) | (b1 << 16) | (b2 << 8) | b3,
            XmlInputEncoding.Ucs4Order4321 => (b3 << 24) | (b2 << 16) | (b1 << 8) | b0,
            XmlInputEncoding.Ucs4Order2143 => (b1 << 24) | (b0 << 16) | (b3 << 8) | b2,
            _ => (b2 << 24) | (b3 << 16) | (b0 << 8) | b1,
        };
        if (value > 0x10FFFF || value is >= 0xD800 and <= 0xDFFF)
        {
            return ReadStatus.Invalid;
        }

        codePoint = (int)value;
        return ReadStatus.Ok;
    }
}
