namespace NetEvolve.Schemas.XPath.Functions.Html;

using System;
using System.Text;

/// <summary>
/// Decodes the octets of an HTML document (WHATWG HTML, 13.2.3.2, determining the character encoding): a byte order mark first, then the
/// encoding that the caller names, then the encoding that a <c>meta</c> element in the first 1024 octets declares, and UTF-8 otherwise.
/// </summary>
/// <remarks>
/// Limitations: the encodings are UTF-8, UTF-16 (both byte orders), windows-1252 (the encoding that the labels ISO-8859-1, Latin-1, and
/// US-ASCII name, as the Encoding standard defines), and windows-1251, which small embedded tables decode so that no encoding provider is
/// registered and every target framework behaves the same. A label of another encoding is refused when the caller names it and ignored
/// when a <c>meta</c> element names it. Octets that the encoding cannot decode become U+FFFD, as a browser does.
/// </remarks>
internal static class HtmlEncoding
{
    private enum Kind
    {
        Unknown,
        Utf8,
        Utf16Le,
        Utf16Be,
        Windows1252,
        Windows1251,
    }

    private static readonly char[] Windows1252High =
    [
        '\u20AC',
        '\u0081',
        '\u201A',
        '\u0192',
        '\u201E',
        '\u2026',
        '\u2020',
        '\u2021',
        '\u02C6',
        '\u2030',
        '\u0160',
        '\u2039',
        '\u0152',
        '\u008D',
        '\u017D',
        '\u008F',
        '\u0090',
        '\u2018',
        '\u2019',
        '\u201C',
        '\u201D',
        '\u2022',
        '\u2013',
        '\u2014',
        '\u02DC',
        '\u2122',
        '\u0161',
        '\u203A',
        '\u0153',
        '\u009D',
        '\u017E',
        '\u0178',
    ];

    // Octets 0x80 to 0xBF of windows-1251; 0xC0 to 0xFF are U+0410 to U+044F.
    private static readonly char[] Windows1251High =
    [
        '\u0402',
        '\u0403',
        '\u201A',
        '\u0453',
        '\u201E',
        '\u2026',
        '\u2020',
        '\u2021',
        '\u20AC',
        '\u2030',
        '\u0409',
        '\u2039',
        '\u040A',
        '\u040C',
        '\u040B',
        '\u040F',
        '\u0452',
        '\u2018',
        '\u2019',
        '\u201C',
        '\u201D',
        '\u2022',
        '\u2013',
        '\u2014',
        '\u0098',
        '\u2122',
        '\u0459',
        '\u203A',
        '\u045A',
        '\u045C',
        '\u045B',
        '\u045F',
        '\u00A0',
        '\u040E',
        '\u045E',
        '\u0408',
        '\u00A4',
        '\u0490',
        '\u00A6',
        '\u00A7',
        '\u0401',
        '\u00A9',
        '\u0404',
        '\u00AB',
        '\u00AC',
        '\u00AD',
        '\u00AE',
        '\u0407',
        '\u00B0',
        '\u00B1',
        '\u0406',
        '\u0456',
        '\u0491',
        '\u00B5',
        '\u00B6',
        '\u00B7',
        '\u0451',
        '\u2116',
        '\u0454',
        '\u00BB',
        '\u0458',
        '\u0405',
        '\u0455',
        '\u0457',
    ];

    private static readonly UTF8Encoding Utf8 = new(false, false);
    private static readonly UnicodeEncoding Utf16Little = new(false, false, false);
    private static readonly UnicodeEncoding Utf16Big = new(true, false, false);

    /// <summary>Gets the character of a numeric character reference in the range of the C1 controls, as the HTML standard remaps it through windows-1252.</summary>
    /// <param name="codePoint">A code point from U+0080 to U+009F.</param>
    /// <returns>The mapped character.</returns>
    internal static char Windows1252Character(int codePoint) => Windows1252High[codePoint - 0x80];

    /// <summary>Decodes an HTML document.</summary>
    /// <param name="octets">The octets.</param>
    /// <param name="encoding">The encoding that the caller names, <see langword="null"/> for none.</param>
    /// <param name="text">The text when the result is <see langword="true"/>.</param>
    /// <returns><see langword="false"/> when <paramref name="encoding"/> names an encoding that is not supported.</returns>
    internal static bool TryDecode(ReadOnlySpan<byte> octets, string? encoding, out string text)
    {
        text = string.Empty;
        Kind kind;
        var skip = 0;
        if (octets.Length >= 3 && octets[0] == 0xEF && octets[1] == 0xBB && octets[2] == 0xBF)
        {
            kind = Kind.Utf8;
            skip = 3;
        }
        else if (octets.Length >= 2 && octets[0] == 0xFE && octets[1] == 0xFF)
        {
            kind = Kind.Utf16Be;
            skip = 2;
        }
        else if (octets.Length >= 2 && octets[0] == 0xFF && octets[1] == 0xFE)
        {
            kind = Kind.Utf16Le;
            skip = 2;
        }
        else if (encoding is not null)
        {
            kind = Resolve(encoding);
            if (kind == Kind.Unknown)
            {
                return false;
            }
        }
        else
        {
            kind = Prescan(octets);
        }

        text = Decode(octets.Slice(skip), kind);
        return true;
    }

    private static string Decode(ReadOnlySpan<byte> octets, Kind kind)
    {
        switch (kind)
        {
            case Kind.Utf16Le:
                return Utf16Little.GetString(octets.ToArray());
            case Kind.Utf16Be:
                return Utf16Big.GetString(octets.ToArray());
            case Kind.Windows1252:
            case Kind.Windows1251:
                var chars = new char[octets.Length];
                for (var i = 0; i < octets.Length; i++)
                {
                    chars[i] = Map(octets[i], kind);
                }

                return new string(chars);
            case Kind.Unknown:
            case Kind.Utf8:
            default:
                return Utf8.GetString(octets.ToArray());
        }
    }

    private static char Map(byte value, Kind kind)
    {
        if (value < 0x80)
        {
            return (char)value;
        }

        if (kind == Kind.Windows1252)
        {
            return value < 0xA0 ? Windows1252High[value - 0x80] : (char)value;
        }

        return value < 0xC0 ? Windows1251High[value - 0x80] : (char)(0x0410 + value - 0xC0);
    }

    // The prescan of 13.2.3.2: a charset in a meta element within the first 1024 octets; a UTF-16 label there means UTF-8.
    private static Kind Prescan(ReadOnlySpan<byte> octets)
    {
        var length = Math.Min(octets.Length, 1024);
        var head = new char[length];
        for (var i = 0; i < length; i++)
        {
            head[i] = (char)octets[i];
        }

        var text = new string(head);
        var position = 0;
        while (true)
        {
            var meta = text.IndexOf("<meta", position, StringComparison.OrdinalIgnoreCase);
            if (meta < 0)
            {
                break;
            }

            var end = text.AsSpan(meta).IndexOf('>') is var relative and >= 0 ? meta + relative : -1;
            var tag = end < 0 ? text.Substring(meta) : text.Substring(meta, end - meta);
            var found = CharsetOf(tag);
            if (found is not null)
            {
                var kind = Resolve(found);
                if (kind is Kind.Utf16Le or Kind.Utf16Be)
                {
                    return Kind.Utf8;
                }

                if (kind != Kind.Unknown)
                {
                    return kind;
                }
            }

            if (end < 0)
            {
                break;
            }

            position = end;
        }

        return Kind.Utf8;
    }

    private static string? CharsetOf(string tag)
    {
        var at = tag.IndexOf("charset", StringComparison.OrdinalIgnoreCase);
        if (at < 0)
        {
            return null;
        }

        var i = at + "charset".Length;
        while (i < tag.Length && IsSpace(tag[i]))
        {
            i++;
        }

        if (i >= tag.Length || tag[i] != '=')
        {
            return null;
        }

        i++;
        while (i < tag.Length && IsSpace(tag[i]))
        {
            i++;
        }

        if (i >= tag.Length)
        {
            return null;
        }

        var quote = tag[i] is '"' or '\'' ? tag[i] : '\0';
        if (quote != '\0')
        {
            i++;
        }

        var start = i;
        while (
            i < tag.Length
            && (quote != '\0' ? tag[i] != quote : !(IsSpace(tag[i]) || tag[i] is ';' or '/' or '"' or '\''))
        )
        {
            i++;
        }

        return i > start ? tag.Substring(start, i - start) : null;
    }

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\n' or '\f' or '\r';

    private static Kind Resolve(string label)
    {
        switch (HtmlNames.AsciiLower(label.Trim()))
        {
            case "utf-8":
            case "utf8":
            case "unicode-1-1-utf-8":
                return Kind.Utf8;
            case "utf-16le":
            case "utf-16":
            case "ucs-2":
            case "unicode":
            case "csunicode":
            case "iso-10646-ucs-2":
                return Kind.Utf16Le;
            case "utf-16be":
                return Kind.Utf16Be;
            case "windows-1252":
            case "cp1252":
            case "x-cp1252":
            case "iso-8859-1":
            case "iso8859-1":
            case "iso_8859-1":
            case "latin1":
            case "l1":
            case "us-ascii":
            case "ascii":
                return Kind.Windows1252;
            case "windows-1251":
            case "cp1251":
            case "x-cp1251":
                return Kind.Windows1251;
            default:
                return Kind.Unknown;
        }
    }
}
