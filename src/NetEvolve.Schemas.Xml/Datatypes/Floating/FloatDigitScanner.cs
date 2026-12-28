namespace NetEvolve.Schemas.Xml.Datatypes.Floating;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;

/// <summary>
/// Scans the mantissa of an <c>xs:float</c> or <c>xs:double</c> form without creating an <see cref="XsdDecimal"/>.
/// </summary>
/// <remarks>
/// The lexical rules, the digit cap (<see cref="XsdDecimal.DefaultMaxDigits"/>, DT0010), the error codes, and the error offsets are
/// those of <see cref="XsdDecimal.Parse"/>. A form with more than 19 significant digits keeps its first
/// <see cref="KeptDigits"/> significant digits and a sticky bit for the rest, which is all a correctly rounded result of either type needs.
/// </remarks>
internal static class FloatDigitScanner
{
    /// <summary>The number of significant digits that decide the rounding of a double; a binary64 midpoint has at most 767.</summary>
    internal const int KeptDigits = 800;

    /// <summary>The longest digit run <see cref="Collect"/> returns: the kept digits and the sticky digit.</summary>
    internal const int MaxCollected = KeptDigits + 1;

    /// <summary>The most significant digits an unsigned 64-bit integer holds without overflow.</summary>
    internal const int InlineDigits = 19;

    /// <summary>Scans the mantissa: an optional sign, digits, and at most one decimal point with at least one digit.</summary>
    /// <param name="mantissa">The lexical form up to the exponent marker.</param>
    /// <param name="scan">The digit layout, when the scan succeeds.</param>
    /// <param name="offset">The offset of the error.</param>
    /// <returns>The error, or <see cref="DatatypeError.None"/>.</returns>
    internal static DatatypeError Scan(ReadOnlySpan<char> mantissa, out FloatDigitScan scan, out int offset)
    {
        scan = default;
        offset = 0;
        var negative = mantissa.Length > 0 && mantissa[0] == '-';
        var start = mantissa.Length > 0 && (negative || mantissa[0] == '+') ? 1 : 0;
#if NET
        if (mantissa.Length > VectorThreshold && TryScanLongForm(mantissa, negative, start, out scan))
        {
            return DatatypeError.None;
        }
#endif
        var total = 0;
        var fraction = 0;
        var seenPoint = false;
        var first = -1;
        var last = -1;
        for (var i = start; i < mantissa.Length; i++)
        {
            var c = mantissa[i];
            if (c == '.')
            {
                if (seenPoint)
                {
                    offset = i;
                    return DatatypeError.InvalidLexicalForm;
                }

                seenPoint = true;
            }
            else if (c is >= '0' and <= '9')
            {
                if (total == XsdDecimal.DefaultMaxDigits)
                {
                    offset = i;
                    return DatatypeError.DigitCap;
                }

                if (c != '0')
                {
                    if (first < 0)
                    {
                        first = total;
                    }

                    last = total;
                }

                if (seenPoint)
                {
                    fraction++;
                }

                total++;
            }
            else
            {
                offset = i;
                return DatatypeError.InvalidCharacter;
            }
        }

        if (total == 0)
        {
            offset = mantissa.Length;
            return DatatypeError.InvalidLexicalForm;
        }

        scan = new FloatDigitScan(negative, start, total, fraction, first, last);
        return DatatypeError.None;
    }

#if NET
    // Below this length the scalar loop is cheaper than the span searches.
    private const int VectorThreshold = 24;

    // The span range searches allocate on this runtime; the set search does not.
    private static readonly System.Buffers.SearchValues<char> Digits = System.Buffers.SearchValues.Create("0123456789");

    // A well-formed long mantissa with the vectorized span searches. Any malformed form, or one over the digit cap, returns false and is
    // left to the scalar loop, which reports the error and its offset.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool TryScanLongForm(ReadOnlySpan<char> mantissa, bool negative, int start, out FloatDigitScan scan)
    {
        scan = default;
        var body = mantissa.Slice(start);
        var point = body.IndexOf('.');
        var integer = point < 0 ? body : body.Slice(0, point);
        var fraction = point < 0 ? default : body.Slice(point + 1);
        var total = integer.Length + fraction.Length;
        if (
            total == 0
            || total > XsdDecimal.DefaultMaxDigits
            || integer.IndexOfAnyExcept(Digits) >= 0
            || fraction.IndexOfAnyExcept(Digits) >= 0
        )
        {
            return false;
        }

        var first = integer.IndexOfAnyExcept('0');
        if (first < 0)
        {
            var inFraction = fraction.IndexOfAnyExcept('0');
            first = inFraction < 0 ? -1 : integer.Length + inFraction;
        }

        var last = -1;
        if (first >= 0)
        {
            var inFraction = fraction.LastIndexOfAnyExcept('0');
            last = inFraction >= 0 ? integer.Length + inFraction : integer.LastIndexOfAnyExcept('0');
        }

        scan = new FloatDigitScan(negative, start, total, fraction.Length, first, last);
        return true;
    }
#endif

    /// <summary>Gets the significant digits of a scan with at most <see cref="InlineDigits"/> of them as an integer.</summary>
    /// <param name="mantissa">The scanned text.</param>
    /// <param name="scan">The digit layout of <paramref name="mantissa"/>.</param>
    /// <returns>The integer value of the digits from the first to the last nonzero digit.</returns>
    internal static ulong Inline(ReadOnlySpan<char> mantissa, in FloatDigitScan scan)
    {
        ulong value = 0;
        var ordinal = -1;
        for (var i = scan.Start; i < mantissa.Length && ordinal < scan.Last; i++)
        {
            if (mantissa[i] != '.' && ++ordinal >= scan.First)
            {
                value = (value * 10) + (ulong)(mantissa[i] - '0');
            }
        }

        return value;
    }

    /// <summary>Copies the first <see cref="KeptDigits"/> significant digits and appends a <c>1</c> when a nonzero digit was dropped.</summary>
    /// <param name="mantissa">The scanned text.</param>
    /// <param name="scan">The digit layout of <paramref name="mantissa"/>.</param>
    /// <param name="digits">At least <see cref="MaxCollected"/> bytes that receive the digit values 0 to 9.</param>
    /// <param name="exponent">The power of ten of the last collected digit, before the exponent of the lexical form.</param>
    /// <returns>The number of collected digits; the last one is the sticky digit when digits were dropped.</returns>
    internal static int Collect(
        ReadOnlySpan<char> mantissa,
        in FloatDigitScan scan,
        Span<byte> digits,
        out int exponent
    )
    {
        var count = 0;
        var ordinal = -1;
        var keep = Math.Min(scan.Significant, KeptDigits);
        var stop = scan.First + keep - 1;
        for (var i = scan.Start; i < mantissa.Length && ordinal < stop; i++)
        {
            if (mantissa[i] != '.' && ++ordinal >= scan.First)
            {
                digits[count++] = (byte)(mantissa[i] - '0');
            }
        }

        var dropped = scan.Significant - keep;
        exponent = dropped - scan.Scale;

        // The last significant digit is nonzero, so any dropped run is nonzero; a trailing 1 stands for it: it never completes a tie.
        if (dropped > 0)
        {
            digits[count++] = 1;
            exponent--;
        }

        return count;
    }
}
