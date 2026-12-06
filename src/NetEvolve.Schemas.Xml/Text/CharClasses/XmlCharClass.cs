namespace NetEvolve.Schemas.Xml.Text.CharClasses;

using System;
using System.Runtime.CompilerServices;

/// <summary>
/// Single implementation of the XML 1.0 (Fifth Edition) character classes <c>Char</c> (production 2),
/// <c>NameStartChar</c> (production 4), <c>NameChar</c> (production 4a), and <c>PubidChar</c> (production 13).
/// </summary>
/// <remarks>
/// The XML 1.1 <c>Char</c>, <c>RestrictedChar</c>, and line-end members are separate (<c>*11</c>, <c>IsRestrictedChar</c>);
/// XML 1.1 name classes equal the Fifth Edition ones, so no extra name members exist.
/// The <see cref="char"/> overloads classify one UTF-16 code unit, so a surrogate is never a match on its own;
/// supplementary code points are reached through the <see cref="int"/> overloads or the span helpers.
/// </remarks>
internal static class XmlCharClass
{
    /// <summary>Production 2 for a UTF-16 code unit. Surrogates are rejected.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsChar(char c) =>
        c >= 0x20 ? c <= 0xD7FF || (c >= 0xE000 && c <= 0xFFFD) : c is '\t' or '\n' or '\r';

    /// <summary>Production 2 for a full code point.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsChar(int codePoint) =>
        codePoint <= 0xFFFF ? codePoint >= 0 && IsChar((char)codePoint) : codePoint <= 0x10FFFF;

    /// <summary>XML 1.1 production 2 for a UTF-16 code unit. Surrogates are rejected.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsChar11(char c) => c >= 0x1 && (c <= 0xD7FF || (c >= 0xE000 && c <= 0xFFFD));

    /// <summary>XML 1.1 production 2 for a full code point.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsChar11(int codePoint) =>
        codePoint <= 0xFFFF ? codePoint >= 0 && IsChar11((char)codePoint) : codePoint <= 0x10FFFF;

    /// <summary>XML 1.1 <c>RestrictedChar</c>: legal only as a character reference, never literally.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsRestrictedChar(int codePoint) =>
        (uint)(codePoint - 0x1) <= 0x8 - 0x1
        || codePoint is 0xB or 0xC
        || (uint)(codePoint - 0xE) <= 0x1F - 0xE
        || (uint)(codePoint - 0x7F) <= 0x84 - 0x7F
        || (uint)(codePoint - 0x86) <= 0x9F - 0x86;

    /// <summary>XML 1.1 line-end characters besides CR and LF: NEL (<c>#x85</c>) and LINE SEPARATOR (<c>#x2028</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsXml11LineEnd(char c) => c is '\u0085' or (char)0x2028;

    /// <summary>Production 13 (<c>PubidChar</c>) for a UTF-16 code unit.</summary>
    internal static bool IsPubidChar(char c) =>
        c
            is ' '
                or '\r'
                or '\n'
                or (>= 'a' and <= 'z')
                or (>= 'A' and <= 'Z')
                or (>= '0' and <= '9')
                or '-'
                or '\''
                or '('
                or ')'
                or '+'
                or ','
                or '.'
                or '/'
                or ':'
                or '='
                or '?'
                or ';'
                or '!'
                or '*'
                or '#'
                or '@'
                or '$'
                or '_'
                or '%';

    /// <summary>Production 4 for a UTF-16 code unit. Surrogates are rejected.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsNameStartChar(char c) =>
        c < 0x80 ? (uint)((c | 0x20) - 'a') <= 'z' - 'a' || c is ':' or '_' : IsNonAsciiNameStart(c);

    /// <summary>Production 4 for a full code point.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsNameStartChar(int codePoint) =>
        codePoint <= 0xFFFF ? codePoint >= 0 && IsNameStartChar((char)codePoint) : codePoint <= 0xEFFFF;

    /// <summary>Production 4a for a UTF-16 code unit. Surrogates are rejected.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsNameChar(char c) =>
        c < 0x80
            ? (uint)((c | 0x20) - 'a') <= 'z' - 'a' || (uint)(c - '0') <= 9 || c is ':' or '_' or '-' or '.'
            : IsNonAsciiNameStart(c) || c == 0xB7 || (c >= 0x300 && c <= 0x36F) || (c >= 0x203F && c <= 0x2040);

    /// <summary>Production 4a for a full code point.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsNameChar(int codePoint) =>
        codePoint <= 0xFFFF ? codePoint >= 0 && IsNameChar((char)codePoint) : codePoint <= 0xEFFFF;

    /// <summary>Returns the index of the first character that is not a <c>Char</c>, or -1 when all are.</summary>
    /// <remarks>A valid surrogate pair counts as one supplementary <c>Char</c>; a lone surrogate does not.</remarks>
    internal static int IndexOfNonChar(ReadOnlySpan<char> text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (IsChar(c))
            {
                continue;
            }

            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                i++;
                continue;
            }

            return i;
        }

        return -1;
    }

    /// <summary>Returns the index of the first character that is not an XML 1.1 <c>Char</c>, or -1 when all are.</summary>
    /// <remarks>Same surrogate-pair rule as <see cref="IndexOfNonChar"/>.</remarks>
    internal static int IndexOfNonChar11(ReadOnlySpan<char> text) => IndexOfFirst(text, restricted: false);

    /// <summary>Returns the index of the first restricted or non-<c>Char</c> character of XML 1.1, or -1 when none.</summary>
    /// <remarks>Same surrogate-pair rule as <see cref="IndexOfNonChar"/>.</remarks>
    internal static int IndexOfRestrictedOrNonChar(ReadOnlySpan<char> text) => IndexOfFirst(text, restricted: true);

    private static int IndexOfFirst(ReadOnlySpan<char> text, bool restricted)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (IsChar11(c))
            {
                if (restricted && IsRestrictedChar(c))
                {
                    return i;
                }

                continue;
            }

            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                i++;
                continue;
            }

            return i;
        }

        return -1;
    }

    /// <summary>Returns the length in UTF-16 code units of the leading <c>Name</c> (production 5), or 0 if none.</summary>
    internal static int NameLength(ReadOnlySpan<char> text)
    {
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            int width;
            bool ok;
            if (char.IsHighSurrogate(c))
            {
                // Valid pairs map to U+10000..U+10FFFF; only up to U+EFFFF is a name character.
                if (i + 1 >= text.Length || !char.IsLowSurrogate(text[i + 1]))
                {
                    break;
                }

                width = 2;
                ok = c <= 0xDB7F;
            }
            else
            {
                width = 1;
                ok = i == 0 ? IsNameStartChar(c) : IsNameChar(c);
            }

            if (!ok)
            {
                break;
            }

            i += width;
        }

        return i;
    }

    private static bool IsNonAsciiNameStart(char c) =>
        (c >= 0xC0 && c <= 0xD6)
        || (c >= 0xD8 && c <= 0xF6)
        || (c >= 0xF8 && c <= 0x2FF)
        || (c >= 0x370 && c <= 0x37D)
        || (c >= 0x37F && c <= 0x1FFF)
        || c is '\u200C' or '\u200D'
        || (c >= 0x2070 && c <= 0x218F)
        || (c >= 0x2C00 && c <= 0x2FEF)
        || (c >= 0x3001 && c <= 0xD7FF)
        || (c >= 0xF900 && c <= 0xFDCF)
        || (c >= 0xFDF0 && c <= 0xFFFD);
}
