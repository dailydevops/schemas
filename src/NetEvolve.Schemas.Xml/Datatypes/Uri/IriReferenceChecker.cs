namespace NetEvolve.Schemas.Xml.Datatypes.Uri;

using System;

/// <summary>
/// Span-based recursive-descent check of the RFC 3987 <c>IRI-reference</c> grammar (section 2.2). It allocates nothing and
/// reports the offset of the first character that cannot continue a valid reference.
/// </summary>
internal static class IriReferenceChecker
{
    [Flags]
    private enum Set
    {
        None = 0,
        Colon = 1,
        At = 2,
        Slash = 4,
        QuerySlash = 8, // "/" and "?" inside iquery and ifragment
        Private = 16,
    }

    private const Set Path = Set.Colon | Set.At | Set.Slash;
    private const Set Query = Set.Colon | Set.At | Set.QuerySlash | Set.Private;
    private const Set Fragment = Set.Colon | Set.At | Set.QuerySlash;

    /// <summary>Returns the offset of the first invalid character, or -1 when the whole text is an <c>IRI-reference</c>.</summary>
    internal static int IndexOfInvalid(ReadOnlySpan<char> s)
    {
        var pos = 0;
        var hasScheme = false;
        if (s.Length > 0 && IsAlpha(s[0]))
        {
            var j = 1;
            while (j < s.Length && (IsAlpha(s[j]) || IsDigit(s[j]) || s[j] is '+' or '-' or '.'))
            {
                j++;
            }

            if (j < s.Length && s[j] == ':')
            {
                hasScheme = true;
                pos = j + 1;
            }
        }

        var hasAuthority = s.Slice(pos).StartsWith("//".AsSpan(), StringComparison.Ordinal);
        if (hasAuthority)
        {
            var authorityEnd = IndexOfAny(s, pos + 2, "/?#");
            var bad = Authority(s, pos + 2, authorityEnd);
            if (bad >= 0)
            {
                return bad;
            }

            pos = authorityEnd;
        }

        var pathEnd = IndexOfAny(s, pos, "?#");
        if (!hasScheme && !hasAuthority)
        {
            // ipath-noscheme: the first segment must not contain a colon.
            var segmentEnd = IndexOfAny(s, pos, "/?#");
            var colon = s.Slice(pos, segmentEnd - pos).IndexOf(':');
            if (colon >= 0)
            {
                return pos + colon;
            }
        }

        var invalid = Scan(s, pos, pathEnd, Path);
        if (invalid >= 0)
        {
            return invalid;
        }

        pos = pathEnd;
        if (pos < s.Length && s[pos] == '?')
        {
            var queryEnd = IndexOfAny(s, pos + 1, "#");
            invalid = Scan(s, pos + 1, queryEnd, Query);
            if (invalid >= 0)
            {
                return invalid;
            }

            pos = queryEnd;
        }

        return pos < s.Length ? Scan(s, pos + 1, s.Length, Fragment) : -1;
    }

    private static int Authority(ReadOnlySpan<char> s, int start, int end)
    {
        var at = s.Slice(start, end - start).IndexOf('@');
        var hostStart = start;
        if (at >= 0)
        {
            var bad = Scan(s, start, start + at, Set.Colon);
            if (bad >= 0)
            {
                return bad;
            }

            hostStart = start + at + 1;
        }

        if (hostStart < end && s[hostStart] == '[')
        {
            var close = s.Slice(hostStart, end - hostStart).IndexOf(']');
            if (close < 0)
            {
                return hostStart;
            }

            var bad = IpLiteral(s, hostStart + 1, hostStart + close);
            if (bad >= 0)
            {
                return bad;
            }

            var next = hostStart + close + 1;
            return next == end ? -1
                : s[next] == ':' ? Port(s, next + 1, end)
                : next;
        }

        var colon = s.Slice(hostStart, end - hostStart).IndexOf(':');
        if (colon < 0)
        {
            return Scan(s, hostStart, end, Set.None);
        }

        var invalid = Scan(s, hostStart, hostStart + colon, Set.None);
        return invalid >= 0 ? invalid : Port(s, hostStart + colon + 1, end);
    }

    private static int Port(ReadOnlySpan<char> s, int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            if (!IsDigit(s[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private static int IpLiteral(ReadOnlySpan<char> s, int start, int end)
    {
        if (start < end && s[start] is 'v' or 'V')
        {
            // IPvFuture = "v" 1*HEXDIG "." 1*( unreserved / sub-delims / ":" )
            var i = start + 1;
            var hex = i;
            while (i < end && IsHex(s[i]))
            {
                i++;
            }

            if (i == hex || i >= end || s[i] != '.')
            {
                return i;
            }

            i++;
            if (i == end)
            {
                return end;
            }

            for (; i < end; i++)
            {
                if (!(IsUnreserved(s[i]) || IsSubDelim(s[i]) || s[i] == ':'))
                {
                    return i;
                }
            }

            return -1;
        }

        return Ipv6(s, start, end);
    }

    internal static int Ipv6(ReadOnlySpan<char> s, int start, int end)
    {
        var i = start;
        var groups = 0;
        var compressed = false;
        if (end - start >= 2 && s[i] == ':' && s[i + 1] == ':')
        {
            compressed = true;
            i += 2;
        }
        else if (i < end && s[i] == ':')
        {
            return i;
        }

        while (i < end)
        {
            var seg = i;
            while (i < end && i - seg < 4 && IsHex(s[i]))
            {
                i++;
            }

            if (i < end && s[i] == '.')
            {
                // Trailing IPv4address: it takes the place of two groups.
                var bad = Ipv4(s, seg, end);
                if (bad >= 0)
                {
                    return bad;
                }

                groups += 2;
                break;
            }

            if (i == seg)
            {
                return i;
            }

            groups++;
            if (i == end)
            {
                break;
            }

            if (s[i] != ':')
            {
                return i;
            }

            i++;
            if (i < end && s[i] == ':')
            {
                if (compressed)
                {
                    return i;
                }

                compressed = true;
                i++;
            }
            else if (i == end)
            {
                return i; // a single trailing colon
            }
        }

        return (compressed ? groups <= 7 : groups == 8) ? -1 : end;
    }

    private static int Ipv4(ReadOnlySpan<char> s, int start, int end)
    {
        var i = start;
        for (var octet = 0; octet < 4; octet++)
        {
            var seg = i;
            var value = 0;
            while (i < end && IsDigit(s[i]) && i - seg < 3)
            {
                value = (value * 10) + (s[i] - '0');
                i++;
            }

            if (i == seg)
            {
                return i;
            }

            if (value > 255 || (i - seg > 1 && s[seg] == '0'))
            {
                return seg;
            }

            if (octet < 3)
            {
                if (i >= end || s[i] != '.')
                {
                    return i;
                }

                i++;
            }
        }

        return i == end ? -1 : i;
    }

    // Checks ipchar-style text: iunreserved, pct-encoded, sub-delims, ucschar and, per set, the extra characters.
    private static int Scan(ReadOnlySpan<char> s, int start, int end, Set set)
    {
        var i = start;
        while (i < end)
        {
            var c = s[i];
            if (c < 0x80)
            {
                if (c == '%')
                {
                    if (i + 2 >= end || !IsHex(s[i + 1]) || !IsHex(s[i + 2]))
                    {
                        return i;
                    }

                    i += 3;
                    continue;
                }

                var ok =
                    IsAlpha(c)
                    || IsDigit(c)
                    || IsUnreserved(c)
                    || IsSubDelim(c)
                    || (c == ':' && (set & Set.Colon) != 0)
                    || (c == '@' && (set & Set.At) != 0)
                    || (c == '/' && (set & (Set.Slash | Set.QuerySlash)) != 0)
                    || (c == '?' && (set & Set.QuerySlash) != 0);
                if (!ok)
                {
                    return i;
                }

                i++;
                continue;
            }

            int cp = c;
            var width = 1;
            if (char.IsHighSurrogate(c))
            {
                if (i + 1 >= end || !char.IsLowSurrogate(s[i + 1]))
                {
                    return i;
                }

                cp = char.ConvertToUtf32(c, s[i + 1]);
                width = 2;
            }
            else if (char.IsLowSurrogate(c))
            {
                return i;
            }

            if (!IsUcsChar(cp) && !((set & Set.Private) != 0 && IsPrivate(cp)))
            {
                return i;
            }

            i += width;
        }

        return -1;
    }

    private static int IndexOfAny(ReadOnlySpan<char> s, int start, string delimiters)
    {
        var i = s.Slice(start).IndexOfAny(delimiters.AsSpan());
        return i < 0 ? s.Length : start + i;
    }

    private static bool IsUcsChar(int cp) =>
        cp is >= 0xA0 and <= 0xD7FF
        || cp is >= 0xF900 and <= 0xFDCF
        || cp is >= 0xFDF0 and <= 0xFFEF
        || (cp is >= 0x10000 and <= 0xDFFFD && (cp & 0xFFFF) <= 0xFFFD)
        || (cp is >= 0xE1000 and <= 0xEFFFD && (cp & 0xFFFF) <= 0xFFFD);

    private static bool IsPrivate(int cp) =>
        cp is >= 0xE000 and <= 0xF8FF || cp is >= 0xF0000 and <= 0xFFFFD || cp is >= 0x100000 and <= 0x10FFFD;

    private static bool IsAlpha(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z';

    private static bool IsDigit(char c) => c is >= '0' and <= '9';

    private static bool IsHex(char c) => IsDigit(c) || c is >= 'a' and <= 'f' or >= 'A' and <= 'F';

    private static bool IsUnreserved(char c) => IsAlpha(c) || IsDigit(c) || c is '-' or '.' or '_' or '~';

    private static bool IsSubDelim(char c) =>
        c is '!' or '$' or '&' or '\'' or '(' or ')' or '*' or '+' or ',' or ';' or '=';
}
