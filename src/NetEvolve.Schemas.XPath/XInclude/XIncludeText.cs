namespace NetEvolve.Schemas.XPath.XInclude;

using System;
using System.Runtime.InteropServices;
using System.Text;

/// <summary>Decodes the bytes of an <c>xi:include</c> element with <c>parse="text"</c>.</summary>
/// <remarks>
/// Limitation: the encodings are a fixed set, UTF-8, UTF-16 (with and without byte order; unmarked text is detected by its leading &lt;? characters), US-ASCII, ISO-8859-1, EBCDIC Cp037 (detected by its leading "&lt;?xm" bytes or named IBM037, CP037, EBCDIC-CP-US), UTF-32 and UCS-4 (all four octet orders; UTF-32, UCS-4, and ISO-10646-UCS-4 take the order from a byte order mark or the leading &lt;? characters, UTF-32BE and UTF-32LE name it), ISO-8859-15, and windows-1252 (CP1252), so every
/// target framework decodes alike; another name is <c>SCH-UNSUPPORTED</c>. A byte sequence the encoding forbids and a character
/// XML does not allow are <c>SCH-MODULE-INVALID</c>. Line ends are kept as they are.
/// </remarks>
internal static class XIncludeText
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    private static readonly Encoding Utf16Little = new UnicodeEncoding(false, false, true);
    private static readonly Encoding Utf16Big = new UnicodeEncoding(true, false, true);
    private static readonly Encoding Ascii = Encoding.GetEncoding(
        "us-ascii",
        EncoderFallback.ExceptionFallback,
        DecoderFallback.ExceptionFallback
    );
    private static readonly Encoding Latin1 = Encoding.GetEncoding(
        "iso-8859-1",
        EncoderFallback.ExceptionFallback,
        DecoderFallback.ExceptionFallback
    );

    // Cp037 (IBM037, EBCDIC-CP-US) built in, so every target framework decodes alike without a code-pages provider.
    private static readonly ushort[] Cp037 =
    [
        0x0000,
        0x0001,
        0x0002,
        0x0003,
        0x009C,
        0x0009,
        0x0086,
        0x007F,
        0x0097,
        0x008D,
        0x008E,
        0x000B,
        0x000C,
        0x000D,
        0x000E,
        0x000F,
        0x0010,
        0x0011,
        0x0012,
        0x0013,
        0x009D,
        0x0085,
        0x0008,
        0x0087,
        0x0018,
        0x0019,
        0x0092,
        0x008F,
        0x001C,
        0x001D,
        0x001E,
        0x001F,
        0x0080,
        0x0081,
        0x0082,
        0x0083,
        0x0084,
        0x000A,
        0x0017,
        0x001B,
        0x0088,
        0x0089,
        0x008A,
        0x008B,
        0x008C,
        0x0005,
        0x0006,
        0x0007,
        0x0090,
        0x0091,
        0x0016,
        0x0093,
        0x0094,
        0x0095,
        0x0096,
        0x0004,
        0x0098,
        0x0099,
        0x009A,
        0x009B,
        0x0014,
        0x0015,
        0x009E,
        0x001A,
        0x0020,
        0x00A0,
        0x00E2,
        0x00E4,
        0x00E0,
        0x00E1,
        0x00E3,
        0x00E5,
        0x00E7,
        0x00F1,
        0x00A2,
        0x002E,
        0x003C,
        0x0028,
        0x002B,
        0x007C,
        0x0026,
        0x00E9,
        0x00EA,
        0x00EB,
        0x00E8,
        0x00ED,
        0x00EE,
        0x00EF,
        0x00EC,
        0x00DF,
        0x0021,
        0x0024,
        0x002A,
        0x0029,
        0x003B,
        0x00AC,
        0x002D,
        0x002F,
        0x00C2,
        0x00C4,
        0x00C0,
        0x00C1,
        0x00C3,
        0x00C5,
        0x00C7,
        0x00D1,
        0x00A6,
        0x002C,
        0x0025,
        0x005F,
        0x003E,
        0x003F,
        0x00F8,
        0x00C9,
        0x00CA,
        0x00CB,
        0x00C8,
        0x00CD,
        0x00CE,
        0x00CF,
        0x00CC,
        0x0060,
        0x003A,
        0x0023,
        0x0040,
        0x0027,
        0x003D,
        0x0022,
        0x00D8,
        0x0061,
        0x0062,
        0x0063,
        0x0064,
        0x0065,
        0x0066,
        0x0067,
        0x0068,
        0x0069,
        0x00AB,
        0x00BB,
        0x00F0,
        0x00FD,
        0x00FE,
        0x00B1,
        0x00B0,
        0x006A,
        0x006B,
        0x006C,
        0x006D,
        0x006E,
        0x006F,
        0x0070,
        0x0071,
        0x0072,
        0x00AA,
        0x00BA,
        0x00E6,
        0x00B8,
        0x00C6,
        0x00A4,
        0x00B5,
        0x007E,
        0x0073,
        0x0074,
        0x0075,
        0x0076,
        0x0077,
        0x0078,
        0x0079,
        0x007A,
        0x00A1,
        0x00BF,
        0x00D0,
        0x00DD,
        0x00DE,
        0x00AE,
        0x005E,
        0x00A3,
        0x00A5,
        0x00B7,
        0x00A9,
        0x00A7,
        0x00B6,
        0x00BC,
        0x00BD,
        0x00BE,
        0x005B,
        0x005D,
        0x00AF,
        0x00A8,
        0x00B4,
        0x00D7,
        0x007B,
        0x0041,
        0x0042,
        0x0043,
        0x0044,
        0x0045,
        0x0046,
        0x0047,
        0x0048,
        0x0049,
        0x00AD,
        0x00F4,
        0x00F6,
        0x00F2,
        0x00F3,
        0x00F5,
        0x007D,
        0x004A,
        0x004B,
        0x004C,
        0x004D,
        0x004E,
        0x004F,
        0x0050,
        0x0051,
        0x0052,
        0x00B9,
        0x00FB,
        0x00FC,
        0x00F9,
        0x00FA,
        0x00FF,
        0x005C,
        0x00F7,
        0x0053,
        0x0054,
        0x0055,
        0x0056,
        0x0057,
        0x0058,
        0x0059,
        0x005A,
        0x00B2,
        0x00D4,
        0x00D6,
        0x00D2,
        0x00D3,
        0x00D5,
        0x0030,
        0x0031,
        0x0032,
        0x0033,
        0x0034,
        0x0035,
        0x0036,
        0x0037,
        0x0038,
        0x0039,
        0x00B3,
        0x00DB,
        0x00DC,
        0x00D9,
        0x00DA,
        0x009F,
    ];

    // The characters of windows-1252 at 0x80..0x9F; 0xFFFF marks the five undefined bytes.
    private static readonly ushort[] Windows1252High =
    [
        0x20AC,
        0xFFFF,
        0x201A,
        0x0192,
        0x201E,
        0x2026,
        0x2020,
        0x2021,
        0x02C6,
        0x2030,
        0x0160,
        0x2039,
        0x0152,
        0xFFFF,
        0x017D,
        0xFFFF,
        0xFFFF,
        0x2018,
        0x2019,
        0x201C,
        0x201D,
        0x2022,
        0x2013,
        0x2014,
        0x02DC,
        0x2122,
        0x0161,
        0x203A,
        0x0153,
        0xFFFF,
        0x017E,
        0x0178,
    ];

    /// <summary>Decodes the content.</summary>
    /// <param name="content">The bytes of the resource.</param>
    /// <param name="encoding">The value of the <c>encoding</c> attribute, or <see langword="null"/> to detect it.</param>
    /// <param name="codes">The codes of the host.</param>
    /// <param name="text">The text.</param>
    /// <param name="code">The failure code when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the content is decoded and holds only characters XML allows.</returns>
    internal static bool TryDecode(
        ReadOnlyMemory<byte> content,
        string? encoding,
        XIncludeCodes codes,
        out string text,
        out DiagnosticCode code
    )
    {
        // The resolver hands over array-backed memory; only other memory is copied.
        var segment = MemoryMarshal.TryGetArray(content, out var found)
            ? found
            : new ArraySegment<byte>(content.ToArray());
        var bytes = segment.Array!;
        text = string.Empty;
        code = default;
        if (!TrySelect(content.Span, encoding, out var selected, out var skip, out var kind))
        {
            code = codes.Unsupported;
            return false;
        }

        try
        {
            text = kind switch
            {
                Kind.Cp037 => DecodeCp037(bytes, segment.Offset, segment.Count),
                Kind.Latin9 or Kind.Windows1252 => DecodeSingleByte(bytes, segment.Offset, segment.Count, kind),
                Kind.Framework => selected.GetString(bytes, segment.Offset + skip, segment.Count - skip),
                _ => DecodeUcs4(bytes, segment.Offset + skip, segment.Count - skip, kind),
            };
        }
        catch (DecoderFallbackException)
        {
            code = codes.ModuleInvalid;
            return false;
        }

        foreach (var c in text)
        {
            if (c < 0x20 && c != '\t' && c != '\n' && c != '\r' || c == 0xFFFE || c == 0xFFFF)
            {
                text = string.Empty;
                code = codes.ModuleInvalid;
                return false;
            }
        }

        return true;
    }

    private static string DecodeSingleByte(byte[] bytes, int offset, int count, Kind kind)
    {
        var chars = new char[count];
        for (var i = 0; i < count; i++)
        {
            var b = bytes[offset + i];
            var c = (char)b;
            if (kind == Kind.Windows1252 && b >= 0x80 && b <= 0x9F)
            {
                c = (char)Windows1252High[b - 0x80];
                if (c == 0xFFFF)
                {
                    throw new DecoderFallbackException("Undefined windows-1252 byte.");
                }
            }
            else if (kind == Kind.Latin9)
            {
                c = b switch
                {
                    0xA4 => '\u20AC',
                    0xA6 => '\u0160',
                    0xA8 => '\u0161',
                    0xB4 => '\u017D',
                    0xB8 => '\u017E',
                    0xBC => '\u0152',
                    0xBD => '\u0153',
                    0xBE => '\u0178',
                    _ => c,
                };
            }

            chars[i] = c;
        }

        return new string(chars);
    }

    private static string DecodeUcs4(byte[] bytes, int offset, int count, Kind kind)
    {
        if (count % 4 != 0)
        {
            throw new DecoderFallbackException("Incomplete UCS-4 unit.");
        }

        var builder = new StringBuilder(count / 4);
        for (var i = offset; i < offset + count; i += 4)
        {
            // The octet order names the position of each octet from the most significant one: 1234, 4321, 2143, 3412.
            var unit = kind switch
            {
                Kind.Ucs4Order1234 => ((uint)bytes[i] << 24)
                    | ((uint)bytes[i + 1] << 16)
                    | ((uint)bytes[i + 2] << 8)
                    | bytes[i + 3],
                Kind.Ucs4Order4321 => ((uint)bytes[i + 3] << 24)
                    | ((uint)bytes[i + 2] << 16)
                    | ((uint)bytes[i + 1] << 8)
                    | bytes[i],
                Kind.Ucs4Order2143 => ((uint)bytes[i + 1] << 24)
                    | ((uint)bytes[i] << 16)
                    | ((uint)bytes[i + 3] << 8)
                    | bytes[i + 2],
                _ => ((uint)bytes[i + 2] << 24) | ((uint)bytes[i + 3] << 16) | ((uint)bytes[i] << 8) | bytes[i + 1],
            };
            if (unit > 0x10FFFF || (unit >= 0xD800 && unit <= 0xDFFF))
            {
                throw new DecoderFallbackException("Invalid UCS-4 unit.");
            }

            _ = unit < 0x10000 ? builder.Append((char)unit) : builder.Append(char.ConvertFromUtf32((int)unit));
        }

        return builder.ToString();
    }

    // The UCS-4 order read from a byte order mark (U+FEFF) at the start, or null.
    private static Kind? Ucs4Mark(ReadOnlySpan<byte> b) =>
        b.Length < 4 ? null
        : b[0] == 0 && b[1] == 0 && b[2] == 0xFE && b[3] == 0xFF ? Kind.Ucs4Order1234
        : b[0] == 0xFF && b[1] == 0xFE && b[2] == 0 && b[3] == 0 ? Kind.Ucs4Order4321
        : b[0] == 0 && b[1] == 0 && b[2] == 0xFF && b[3] == 0xFE ? Kind.Ucs4Order2143
        : b[0] == 0xFE && b[1] == 0xFF && b[2] == 0 && b[3] == 0 ? Kind.Ucs4Order3412
        : null;

    // "<?" in UCS-4 shows the octet order without a byte order mark (XML appendix F).
    private static Kind? Ucs4Unmarked(ReadOnlySpan<byte> b) =>
        b.Length < 8 ? null
        : b[0] == 0 && b[1] == 0 && b[2] == 0 && b[3] == 0x3C && b[4] == 0 && b[5] == 0 && b[6] == 0 && b[7] == 0x3F
            ? Kind.Ucs4Order1234
        : b[0] == 0x3C && b[1] == 0 && b[2] == 0 && b[3] == 0 && b[4] == 0x3F && b[5] == 0 && b[6] == 0 && b[7] == 0
            ? Kind.Ucs4Order4321
        : b[0] == 0 && b[1] == 0 && b[2] == 0x3C && b[3] == 0 && b[4] == 0 && b[5] == 0 && b[6] == 0x3F && b[7] == 0
            ? Kind.Ucs4Order2143
        : b[0] == 0 && b[1] == 0x3C && b[2] == 0 && b[3] == 0 && b[4] == 0 && b[5] == 0x3F && b[6] == 0 && b[7] == 0
            ? Kind.Ucs4Order3412
        : null;

    private static string DecodeCp037(byte[] bytes, int offset, int count)
    {
        var chars = new char[count];
        for (var i = 0; i < count; i++)
        {
            chars[i] = (char)Cp037[bytes[offset + i]];
        }

        return new string(chars);
    }

    private static bool TrySelect(
        ReadOnlySpan<byte> bytes,
        string? name,
        out Encoding encoding,
        out int skip,
        out Kind kind
    )
    {
        skip = 0;
        kind = Kind.Framework;
        var utf8Bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        var little = bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE;
        var big = bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF;
        switch (name?.ToUpperInvariant())
        {
            case null
                when bytes.Length >= 4 && bytes[0] == 0x4C && bytes[1] == 0x6F && bytes[2] == 0xA7 && bytes[3] == 0x94:
                // "<?xm" in EBCDIC (XML appendix F); Cp037 is the only EBCDIC code page supported.
                encoding = Utf8;
                kind = Kind.Cp037;
                return true;
            case "CP037" or "IBM037" or "EBCDIC-CP-US":
                encoding = Utf8;
                kind = Kind.Cp037;
                return true;
            case null when Ucs4Mark(bytes) is { } order:
                encoding = Utf8;
                kind = order;
                skip = 4;
                return true;
            case null when Ucs4Unmarked(bytes) is { } order:
                encoding = Utf8;
                kind = order;
                return true;
            case "UTF-32BE":
                encoding = Utf8;
                kind = Kind.Ucs4Order1234;
                return true;
            case "UTF-32LE":
                encoding = Utf8;
                kind = Kind.Ucs4Order4321;
                return true;
            case "UTF-32" or "UCS-4" or "ISO-10646-UCS-4":
                encoding = Utf8;
                var marked = Ucs4Mark(bytes);
                kind = marked ?? Ucs4Unmarked(bytes) ?? Kind.Ucs4Order1234;
                skip = marked is null ? 0 : 4;
                return true;
            case "ISO-8859-15":
                encoding = Utf8;
                kind = Kind.Latin9;
                return true;
            case "WINDOWS-1252" or "CP1252":
                encoding = Utf8;
                kind = Kind.Windows1252;
                return true;
            case null:
                // Without a byte order mark, "<?" in UTF-16 shows the byte order (XML appendix F).
                var littleUnmarked =
                    bytes.Length >= 4 && bytes[0] == 0x3C && bytes[1] == 0 && bytes[2] == 0x3F && bytes[3] == 0;
                var bigUnmarked =
                    bytes.Length >= 4 && bytes[0] == 0 && bytes[1] == 0x3C && bytes[2] == 0 && bytes[3] == 0x3F;
                encoding =
                    little || littleUnmarked ? Utf16Little
                    : big || bigUnmarked ? Utf16Big
                    : Utf8;
                skip =
                    little || big ? 2
                    : utf8Bom ? 3
                    : 0;
                return true;
            case "UTF-8":
                encoding = Utf8;
                skip = utf8Bom ? 3 : 0;
                return true;
            case "UTF-16":
                encoding = little ? Utf16Little : Utf16Big;
                skip = little || big ? 2 : 0;
                return true;
            case "UTF-16LE":
                encoding = Utf16Little;
                return true;
            case "UTF-16BE":
                encoding = Utf16Big;
                return true;
            case "US-ASCII":
                encoding = Ascii;
                return true;
            case "ISO-8859-1":
                encoding = Latin1;
                return true;
            default:
                encoding = Utf8;
                return false;
        }
    }

    private enum Kind
    {
        Framework,
        Cp037,
        Latin9,
        Windows1252,
        Ucs4Order1234,
        Ucs4Order4321,
        Ucs4Order2143,
        Ucs4Order3412,
    }
}
