namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System.Globalization;
using System.Text;

/// <summary>Code point helpers: the engine of Invisible XML works on Unicode scalar values, not on UTF-16 units.</summary>
internal static class CodePoints
{
    /// <summary>Decodes a string into code points; an unpaired surrogate is kept as its own value.</summary>
    internal static int[] Decode(string text)
    {
        var points = new int[text.Length];
        var count = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                points[count++] = char.ConvertToUtf32(c, text[i + 1]);
                i++;
            }
            else
            {
                points[count++] = c;
            }
        }

        if (count == points.Length)
        {
            return points;
        }

        var shortened = new int[count];
        System.Array.Copy(points, shortened, count);
        return shortened;
    }

    /// <summary>Appends a code point to a builder.</summary>
    internal static void Append(StringBuilder builder, int point)
    {
        if (point < 0x10000)
        {
            _ = builder.Append((char)point);
        }
        else
        {
            _ = builder.Append(char.ConvertFromUtf32(point));
        }
    }

    /// <summary>Gets the general category of a code point.</summary>
    internal static UnicodeCategory Category(int point) =>
        point < 0x10000
            ? CharUnicodeInfo.GetUnicodeCategory((char)point)
            : CharUnicodeInfo.GetUnicodeCategory(char.ConvertFromUtf32(point), 0);

    /// <summary>Applies the line-end normalization of XML 1.0: a carriage return, with or without a following line feed, becomes one line feed.</summary>
    internal static string NormalizeLineEnds(string text)
    {
        var hasCarriageReturn = false;
        foreach (var c in text)
        {
            if (c == '\r')
            {
                hasCarriageReturn = true;
                break;
            }
        }

        if (!hasCarriageReturn)
        {
            return text;
        }

        var normalized = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r')
            {
                _ = normalized.Append('\n');
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }
            }
            else
            {
                _ = normalized.Append(text[i]);
            }
        }

        return normalized.ToString();
    }

    /// <summary>Determines whether a code point is a surrogate or a noncharacter, which an encoded character of a grammar must not denote.</summary>
    internal static bool IsSurrogateOrNonCharacter(int point) =>
        point is >= 0xD800 and <= 0xDFFF or >= 0xFDD0 and <= 0xFDEF || (point & 0xFFFE) == 0xFFFE;

    /// <summary>Determines whether a code point is a character of XML 1.0.</summary>
    internal static bool IsXmlChar(int point) =>
        point is 0x9 or 0xA or 0xD
        || point is >= 0x20 and <= 0xD7FF
        || point is >= 0xE000 and <= 0xFFFD
        || point is >= 0x10000 and <= 0x10FFFF;
}
