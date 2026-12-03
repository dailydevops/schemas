namespace NetEvolve.Schemas.XPath.Collations;

using System;

/// <summary>
/// The collation key of the built-in collations: every code point as four octets, most significant first, so that comparing the keys octet by
/// octet is the code point order of the strings (a shorter prefix sorts first). The HTML ASCII case-insensitive collation folds A to Z first.
/// </summary>
/// <remarks>Limitation: a key takes four octets per code point; an unpaired surrogate is the code point of its own code unit, as in <see cref="Evaluation.Comparison.CodepointComparison"/>.</remarks>
internal static class CodepointKey
{
    /// <summary>Creates the key of a string.</summary>
    /// <param name="value">The string.</param>
    /// <param name="foldAscii"><see langword="true"/> to fold the letters A to Z to a to z.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public static byte[] Create(string value, bool foldAscii)
    {
        ArgumentNullException.ThrowIfNull(value);

        // A code unit takes at most four octets, and a surrogate pair takes four for two units, so the buffer is never too small.
        var key = new byte[value.Length * 4];
        var length = 0;
        for (var i = 0; i < value.Length; i++)
        {
            var codePoint = (int)value[i];
            if (char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                codePoint = char.ConvertToUtf32(value[i], value[i + 1]);
                i++;
            }
            else if (foldAscii && codePoint is >= 'A' and <= 'Z')
            {
                codePoint |= 0x20;
            }

            key[length++] = (byte)(codePoint >> 24);
            key[length++] = (byte)(codePoint >> 16);
            key[length++] = (byte)(codePoint >> 8);
            key[length++] = (byte)codePoint;
        }

        Array.Resize(ref key, length);
        return key;
    }
}
