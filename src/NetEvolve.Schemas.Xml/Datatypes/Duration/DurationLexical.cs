namespace NetEvolve.Schemas.Xml.Datatypes.Duration;

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;

/// <summary>Scans the <c>PnYnMnDTnHnMnS</c> lexical space without allocating.</summary>
internal static class DurationLexical
{
    // Limitation (design #100, AP-9): every integer component is capped at 17 digits, so the month total fits a long.
    private const int MaxComponentDigits = 17;

    [StructLayout(LayoutKind.Auto)]
    internal struct Parts
    {
        public bool Negative;
        public long Years;
        public long Months;
        public long Days;
        public long Hours;
        public long Minutes;
        public long Seconds;
        public int FractionStart;
        public int FractionLength;

        // The fraction digits as an integer; exact only while FractionLength is at most 18.
        public ulong FractionValue;
    }

    internal static DatatypeError Scan(ReadOnlySpan<char> s, DurationKind kind, out Parts parts, out int errorOffset)
    {
        parts = default;
        errorOffset = 0;
        var i = 0;
        if (s.Length > 0 && s[0] == '-')
        {
            parts.Negative = true;
            i++;
        }

        if ((uint)i >= (uint)s.Length || s[i] != 'P')
        {
            return Fail(s, i, out errorOffset);
        }

        i++;
        var rank = 0;
        var inTime = false;
        var components = 0;
        while ((uint)i < (uint)s.Length)
        {
            if (s[i] == 'T')
            {
                if (inTime || kind == DurationKind.YearMonth)
                {
                    return Fail(s, i, out errorOffset);
                }

                inTime = true;
                i++;
                if (i == s.Length)
                {
                    return Fail(s, i, out errorOffset);
                }

                continue;
            }

            // One walk over the digits accumulates the value; a component of more than 17 digits is rare and
            // recomputes it after the leading zeros are trimmed, so a wrapped accumulator is never used.
            var start = i;
            long value = 0;
            while ((uint)i < (uint)s.Length)
            {
                var digit = (uint)(s[i] - '0');
                if (digit > 9)
                {
                    break;
                }

                value = (value * 10) + digit;
                i++;
            }

            if (i == start)
            {
                return Fail(s, i, out errorOffset);
            }

            var numberEnd = i;
            var dot = -1;
            var fractionLength = 0;
            if (i < s.Length && s[i] == '.')
            {
                dot = i++;
                var fractionStart = i;
                ulong fraction = 0;
                while ((uint)i < (uint)s.Length)
                {
                    var digit = (uint)(s[i] - '0');
                    if (digit > 9)
                    {
                        break;
                    }

                    fraction = (fraction * 10) + digit;
                    i++;
                }

                fractionLength = i - fractionStart;
                parts.FractionStart = fractionStart;
                parts.FractionLength = fractionLength;
                parts.FractionValue = fraction;
                if (fractionLength == 0)
                {
                    return Fail(s, i, out errorOffset);
                }
            }

            if (i == s.Length)
            {
                return Fail(s, i, out errorOffset);
            }

            var next = Rank(s[i], inTime);
            if (next <= rank)
            {
                return Fail(s, i, out errorOffset);
            }

            // A fraction is only allowed on the seconds.
            if (dot >= 0 && next != 6)
            {
                return Fail(s, dot, out errorOffset);
            }

            if ((kind == DurationKind.YearMonth && next > 2) || (kind == DurationKind.DayTime && next < 3))
            {
                return Fail(s, i, out errorOffset);
            }

            if (numberEnd - start > MaxComponentDigits)
            {
                value = TrimLeadingZeros(s, start, numberEnd);
                if (value < 0)
                {
                    errorOffset = start;
                    return DatatypeError.YearOrComponentCap;
                }
            }

            if (fractionLength > XsdDecimal.DefaultMaxDigits && next == 6)
            {
                errorOffset = parts.FractionStart + XsdDecimal.DefaultMaxDigits;
                return DatatypeError.DigitCap;
            }

            switch (next)
            {
                case 1:
                    parts.Years = value;
                    break;
                case 2:
                    parts.Months = value;
                    break;
                case 3:
                    parts.Days = value;
                    break;
                case 4:
                    parts.Hours = value;
                    break;
                case 5:
                    parts.Minutes = value;
                    break;
                default:
                    parts.Seconds = value;
                    break;
            }

            rank = next;
            i++;
            components++;
        }

        return components == 0 ? Fail(s, i, out errorOffset) : DatatypeError.None;
    }

    // A component of more than 17 digits: the value of the digits after the leading zeros, or -1 when more than 17
    // remain. The value is returned, not passed out, so the caller's accumulator stays in a register.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static long TrimLeadingZeros(ReadOnlySpan<char> s, int start, int end)
    {
        var significant = start;
        while (significant < end - 1 && s[significant] == '0')
        {
            significant++;
        }

        if (end - significant > MaxComponentDigits)
        {
            return -1;
        }

        long value = 0;
        for (var i = significant; i < end; i++)
        {
            value = (value * 10) + (s[i] - '0');
        }

        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Rank(char c, bool inTime) =>
        inTime
            ? c switch
            {
                'H' => 4,
                'M' => 5,
                'S' => 6,
                _ => 0,
            }
            : c switch
            {
                'Y' => 1,
                'M' => 2,
                'D' => 3,
                _ => 0,
            };

    // Cold: every rejection leaves the scan loop through here, so the loop itself stays small.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static DatatypeError Fail(ReadOnlySpan<char> s, int offset, out int errorOffset)
    {
        errorOffset = offset;
        return offset < s.Length && !IsLexicalCharacter(s[offset])
            ? DatatypeError.InvalidCharacter
            : DatatypeError.InvalidLexicalForm;
    }

    private static bool IsLexicalCharacter(char c) =>
        c is (>= '0' and <= '9') or '.' or '-' or 'P' or 'T' or 'Y' or 'M' or 'D' or 'H' or 'S';
}
