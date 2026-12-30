namespace NetEvolve.Schemas.XPath.Functions.Uris;

using System;
using System.Text;

/// <summary>
/// The percent-decoding of <c>fn:decode-from-uri</c> and the percent-encoding of <c>fn:build-uri</c> (Functions and Operators 4.0,
/// qt4cg/qtspecs commit f0c99407a0db5b0f23fe892f2c6a66602aaece49).
/// </summary>
/// <remarks>
/// Decoding works on the UTF-8 octets of the value. A percent sign that is not followed by two hexadecimal digits stands for the octets of U+FFFD and
/// consumes up to two of the octets that follow it, so <c>%ü!</c> gives U+FFFD and <c>!</c> (the cases fn-decode-from-uri-13 to 15 of the QT4 suite). The
/// octets are then read as UTF-8 with the replacement of the maximal invalid subpart, the way <see cref="Encoding.UTF8"/> does on current .NET; the reader is
/// written out here so that every target framework agrees. A code point that XML 1.1 does not allow (U+0000, U+FFFE, U+FFFF) becomes U+FFFD as well.
/// </remarks>
internal static class UriText
{
    private const char ReplacementCharacter = '\uFFFD';

    private const string HexDigits = "0123456789ABCDEF";

    /// <summary>Decodes the percent escapes of a value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The decoded string; <paramref name="value"/> itself when it holds no percent sign.</returns>
    internal static string Decode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (IndexOf(value, '%') < 0)
        {
            return value;
        }

        var octets = Encoding.UTF8.GetBytes(value);
        var percents = 0;
        for (var i = 0; i < octets.Length; i++)
        {
            if (octets[i] == (byte)'%')
            {
                percents++;
            }
        }

        // An escape that is not valid grows from one octet to three, so two more octets for every percent sign are enough.
        var decoded = new byte[octets.Length + (2 * percents)];
        var count = 0;
        for (var i = 0; i < octets.Length; i++)
        {
            var octet = octets[i];
            if (octet != (byte)'%')
            {
                decoded[count++] = octet;
                continue;
            }

            if (i + 2 < octets.Length && HexValue(octets[i + 1]) >= 0 && HexValue(octets[i + 2]) >= 0)
            {
                decoded[count++] = (byte)((HexValue(octets[i + 1]) << 4) | HexValue(octets[i + 2]));
                i += 2;
                continue;
            }

            // The octets of U+FFFD take the place of the percent sign and of up to two octets that follow it; three octets replace at most three.
            decoded[count++] = 0xEF;
            decoded[count++] = 0xBF;
            decoded[count++] = 0xBD;
            i += Math.Min(2, octets.Length - i - 1);
        }

        return ReadUtf8(decoded, count);
    }

    /// <summary>Percent-encodes the control characters, the space, and the delimiters of one part of a URI.</summary>
    /// <param name="value">The value.</param>
    /// <param name="part">The part; it decides which delimiters are encoded.</param>
    /// <param name="builder">The builder that receives the result.</param>
    internal static void Encode(string value, UriPart part, StringBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(builder);

        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (NeedsEncoding(c, part))
            {
                _ = builder.Append('%').Append(HexDigits[c >> 4]).Append(HexDigits[c & 0xF]);
            }
            else
            {
                _ = builder.Append(c);
            }
        }
    }

    /// <summary>Finds a character without the culture and without the overload that .NET Standard 2.0 lacks.</summary>
    /// <param name="text">The text.</param>
    /// <param name="c">The character.</param>
    /// <param name="start">The index to start at.</param>
    /// <returns>The index of the first occurrence at or after <paramref name="start"/>, or -1.</returns>
    internal static int IndexOf(string text, char c, int start = 0)
    {
        var index = text.AsSpan(start).IndexOf(c);
        return index < 0 ? -1 : index + start;
    }

    /// <summary>Puts a prefix before the tail of a text, without the span overload of <see cref="string.Concat(string, string)"/> that .NET Standard 2.0 lacks.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="text">The text.</param>
    /// <param name="start">The index at which the tail of the text starts.</param>
    /// <returns>The prefix and the tail.</returns>
    internal static string Prefix(string prefix, string text, int start) =>
        new StringBuilder(prefix).Append(text, start, text.Length - start).ToString();

    private static bool NeedsEncoding(char c, UriPart part) =>
        c <= '\u0020'
        || c == '%'
        || c is '[' or ']'
        || part switch
        {
            UriPart.Path => c is '/' or '?' or '#',
            UriPart.Query => c is '=' or '&' or '#' or '+',
            _ => c == '#',
        };

    private static int HexValue(byte octet) =>
        octet switch
        {
            >= (byte)'0' and <= (byte)'9' => octet - '0',
            >= (byte)'a' and <= (byte)'f' => octet - 'a' + 10,
            >= (byte)'A' and <= (byte)'F' => octet - 'A' + 10,
            _ => -1,
        };

    private static string ReadUtf8(byte[] octets, int length)
    {
        var builder = new StringBuilder(length);
        var i = 0;
        while (i < length)
        {
            var first = octets[i];
            if (first < 0x80)
            {
                _ = builder.Append(first == 0 ? ReplacementCharacter : (char)first);
                i++;
                continue;
            }

            int needed;
            var lower = 0x80;
            var upper = 0xBF;
            int codePoint;
            if (first is >= 0xC2 and <= 0xDF)
            {
                needed = 1;
                codePoint = first & 0x1F;
            }
            else if (first is >= 0xE0 and <= 0xEF)
            {
                needed = 2;
                codePoint = first & 0x0F;
                if (first == 0xE0)
                {
                    lower = 0xA0;
                }
                else if (first == 0xED)
                {
                    upper = 0x9F;
                }
            }
            else if (first is >= 0xF0 and <= 0xF4)
            {
                needed = 3;
                codePoint = first & 0x07;
                if (first == 0xF0)
                {
                    lower = 0x90;
                }
                else if (first == 0xF4)
                {
                    upper = 0x8F;
                }
            }
            else
            {
                _ = builder.Append(ReplacementCharacter);
                i++;
                continue;
            }

            var taken = 1;
            while (taken <= needed && i + taken < length)
            {
                var next = octets[i + taken];
                if (next < lower || next > upper)
                {
                    break;
                }

                codePoint = (codePoint << 6) | (next & 0x3F);
                lower = 0x80;
                upper = 0xBF;
                taken++;
            }

            if (taken <= needed)
            {
                // A truncated sequence: one replacement character stands for the octets that were valid so far.
                _ = builder.Append(ReplacementCharacter);
                i += taken;
                continue;
            }

            Append(builder, codePoint);
            i += taken;
        }

        return builder.ToString();
    }

    private static void Append(StringBuilder builder, int codePoint)
    {
        if (codePoint is 0xFFFE or 0xFFFF)
        {
            _ = builder.Append(ReplacementCharacter);
        }
        else if (codePoint < 0x10000)
        {
            _ = builder.Append((char)codePoint);
        }
        else
        {
            var value = codePoint - 0x10000;
            _ = builder.Append((char)(0xD800 + (value >> 10))).Append((char)(0xDC00 + (value & 0x3FF)));
        }
    }
}

/// <summary>The part of a URI that <see cref="UriText.Encode"/> encodes for.</summary>
internal enum UriPart
{
    /// <summary>A path segment: the space, control characters, and <c>% / ? # [ ]</c>.</summary>
    Path,

    /// <summary>A key or a value of the query: the space, control characters, and <c>% = &amp; # + [ ]</c>.</summary>
    Query,

    /// <summary>The fragment: the space, control characters, and <c>% # [ ]</c>.</summary>
    Fragment,
}
