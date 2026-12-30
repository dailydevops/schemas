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

    /// <summary>Determines whether a code point is a character of XML 1.0.</summary>
    internal static bool IsXmlChar(int point) =>
        point is 0x9 or 0xA or 0xD
        || point is >= 0x20 and <= 0xD7FF
        || point is >= 0xE000 and <= 0xFFFD
        || point is >= 0x10000 and <= 0x10FFFF;
}
