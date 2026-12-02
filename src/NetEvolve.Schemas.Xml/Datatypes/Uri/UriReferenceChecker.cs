namespace NetEvolve.Schemas.Xml.Datatypes.Uri;

using System;

/// <summary>
/// Span-based check of the RFC 2396 <c>URI-reference</c> grammar as amended by RFC 2732 (bracketed IPv6 hosts). It allocates
/// nothing and reports the offset of the first character that cannot continue a valid reference. Characters that the XLink
/// escaping algorithm (XLink 1.0, section 5.4, used by XSD 1.0 for <c>anyURI</c>) percent-encodes before the check, namely
/// non-ASCII characters, controls, the space and the characters <c>&lt; &gt; " { } | \ ^ `</c>, are accepted wherever a
/// character may occur; a <c>%</c> must start a valid <c>escaped</c> triplet.
/// </summary>
internal static class UriReferenceChecker
{
    [Flags]
    private enum Set
    {
        None = 0,
        Path = 1, // pchar extras: ":" "@" "&" "=" "+" "$" "," plus ";" and "/"
        RelSegment = 2, // rel_segment: like Path, but no ":"
        Authority = 4, // reg_name / userinfo extras: "$" "," ";" ":" "@" "&" "=" "+"
        Uric = 8, // reserved (including "[" "]" per RFC 2732)
    }

    /// <summary>Returns the offset of the first invalid character, or -1 when the whole text is a <c>URI-reference</c>.</summary>
    internal static int IndexOfInvalid(ReadOnlySpan<char> s)
    {
        var hash = s.IndexOf('#');
        var bodyEnd = hash < 0 ? s.Length : hash;
        var bad = Body(s, bodyEnd);
        return bad >= 0 || hash < 0 ? bad : Scan(s, hash + 1, s.Length, Set.Uric);
    }

    private static int Body(ReadOnlySpan<char> s, int end)
    {
        var pos = 0;
        var hasScheme = false;
        if (end > 0 && IsAlpha(s[0]))
        {
            var j = 1;
            while (j < end && (IsAlpha(s[j]) || IsDigit(s[j]) || s[j] is '+' or '-' or '.'))
            {
                j++;
            }

            if (j < end && s[j] == ':')
            {
                hasScheme = true;
                pos = j + 1;
            }
        }

        if (hasScheme && (pos == end || s[pos] != '/'))
        {
            // opaque_part = uric_no_slash *uric
            return pos == end ? pos : Scan(s, pos, end, Set.Uric);
        }

        if (end - pos >= 2 && s[pos] == '/' && s[pos + 1] == '/')
        {
            var authorityEnd = IndexOfAny(s, pos + 2, end, '/', '?');
            var bad = Authority(s, pos + 2, authorityEnd);
            if (bad >= 0)
            {
                return bad;
            }

            pos = authorityEnd;
        }
        else if (!hasScheme && pos < end && s[pos] != '/' && s[pos] != '?')
        {
            // rel_path: the first segment must not contain a colon.
            var segmentEnd = IndexOfAny(s, pos, end, '/', '?');
            var bad = Scan(s, pos, segmentEnd, Set.RelSegment);
            if (bad >= 0)
            {
                return bad;
            }

            pos = segmentEnd;
        }

        var pathEnd = IndexOfAny(s, pos, end, '?', '?');
        var invalid = Scan(s, pos, pathEnd, Set.Path);
        return invalid >= 0 || pathEnd == end ? invalid : Scan(s, pathEnd + 1, end, Set.Uric);
    }

    private static int Authority(ReadOnlySpan<char> s, int start, int end)
    {
        var at = s.Slice(start, end - start).IndexOf('@');
        var hostStart = at < 0 ? start : start + at + 1;
        if (hostStart >= end || s[hostStart] != '[')
        {
            return Scan(s, start, end, Set.Authority);
        }

        var bad = Scan(s, start, hostStart, Set.Authority);
        if (bad >= 0)
        {
            return bad;
        }

        var close = s.Slice(hostStart, end - hostStart).IndexOf(']');
        if (close < 0)
        {
            return hostStart;
        }

        bad = IriReferenceChecker.Ipv6(s, hostStart + 1, hostStart + close);
        if (bad >= 0)
        {
            return bad;
        }

        var next = hostStart + close + 1;
        if (next == end)
        {
            return -1;
        }

        if (s[next] != ':')
        {
            return next;
        }

        for (var i = next + 1; i < end; i++)
        {
            if (!IsDigit(s[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private static int Scan(ReadOnlySpan<char> s, int start, int end, Set set)
    {
        for (var i = start; i < end; i++)
        {
            var c = s[i];
            if (c == '%')
            {
                if (i + 2 >= end || !IsHex(s[i + 1]) || !IsHex(s[i + 2]))
                {
                    return i;
                }

                i += 2;
            }
            else if (!(IsUnreserved(c) || IsEscapable(c) || IsExtra(c, set)))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsExtra(char c, Set set) =>
        set switch
        {
            Set.Path => c is ':' or '@' or '&' or '=' or '+' or '$' or ',' or ';' or '/',
            Set.RelSegment => c is '@' or '&' or '=' or '+' or '$' or ',' or ';',
            Set.Authority => c is '$' or ',' or ';' or ':' or '@' or '&' or '=' or '+',
            _ => c is ';' or '/' or '?' or ':' or '@' or '&' or '=' or '+' or '$' or ',' or '[' or ']',
        };

    private static int IndexOfAny(ReadOnlySpan<char> s, int start, int end, char a, char b)
    {
        var i = s.Slice(start, end - start).IndexOfAny(a, b);
        return i < 0 ? end : start + i;
    }

    // The characters the XLink escaping algorithm percent-encodes before the RFC 2396 check.
    private static bool IsEscapable(char c) =>
        c <= ' ' || c >= '\u007F' || c is '<' or '>' or '"' or '{' or '}' or '|' or '\\' or '^' or '`';

    private static bool IsAlpha(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z';

    private static bool IsDigit(char c) => c is >= '0' and <= '9';

    private static bool IsHex(char c) => IsDigit(c) || c is >= 'a' and <= 'f' or >= 'A' and <= 'F';

    private static bool IsUnreserved(char c) =>
        IsAlpha(c) || IsDigit(c) || c is '-' or '_' or '.' or '!' or '~' or '*' or '\'' or '(' or ')';
}
