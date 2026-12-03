namespace NetEvolve.Schemas.Xml.Datatypes.Floating;

using System;

/// <summary>
/// Correctly rounded conversion of <c>mantissa x 10^exponent</c> to a binary value for a 64-bit mantissa and any decimal exponent,
/// in fixed-size <see langword="stackalloc"/> buffers instead of <see cref="System.Numerics.BigInteger"/>, so it never allocates.
/// </summary>
/// <remarks>
/// The results are identical to <see cref="BinaryFloat.Round"/>: the exact quotient is formed with restoring division and the
/// remainder decides ties to even. Hopeless exponents return infinity or zero before any buffer is filled, which bounds every
/// operand: to <see cref="Limbs"/> 32-bit limbs for a 64-bit mantissa, and to the limbs of the digit count and the exponent (at most
/// about 3,900 bits for 801 digits) for a decimal digit run.
/// </remarks>
internal static class BoundedBinaryFloat
{
    // 10^343 needs 1140 bits and the shifted dividend 55 more; 40 limbs hold 1280 bits.
    private const int Limbs = 40;

    // The stack buffers rely on the zeroed stackalloc of this project (no SkipLocalsInit).
    // Slack above the operand size for the shifted dividend, the quotient bits, and the doubled remainder.
    private const int ExtraLimbs = 6;

    private const uint TenPow9 = 1_000_000_000;

    /// <summary>Rounds <c>mantissa x 10^exponent</c> to the nearest binary value, ties to even.</summary>
    /// <param name="mantissa">The positive mantissa.</param>
    /// <param name="exponent">The decimal exponent.</param>
    /// <param name="single">Round to 24 bits instead of 53; the result is still returned as the exactly equal double.</param>
    /// <returns>The rounded magnitude; infinity on overflow, zero on underflow.</returns>
    internal static double Round(ulong mantissa, int exponent, bool single)
    {
        // Same early exits as BinaryFloat.Round; they bound the power of ten to what the buffers hold.
        var approx = (long)((BitLength(mantissa) - 1) * 0.30102999566398);
        if (approx + exponent > (single ? 38 : 308))
        {
            return double.PositiveInfinity;
        }

        if (approx + 1 + exponent < (single ? -46 : -324))
        {
            return 0.0;
        }

        Span<uint> numerator = stackalloc uint[Limbs];
        Span<uint> denominator = stackalloc uint[Limbs];
        Span<uint> dividend = stackalloc uint[Limbs];
        Span<uint> divisor = stackalloc uint[Limbs];

        SetValue(numerator, mantissa);
        if (exponent >= 0)
        {
            // An integer: no division, the rounding is a shift.
            MultiplyByPowerOfTen(numerator, exponent);
            return RoundInteger(numerator, single);
        }

        SetValue(denominator, 1);
        MultiplyByPowerOfTen(denominator, -exponent);
        return RoundQuotient(numerator, denominator, dividend, divisor, single);
    }

    /// <summary>Rounds <c>digits x 10^exponent</c> to the nearest binary value, ties to even, for up to <see cref="FloatDigitScanner.MaxCollected"/> decimal digits.</summary>
    /// <param name="digits">The digit values 0 to 9, most significant first; the first one is not zero.</param>
    /// <param name="exponent">The power of ten of the last digit.</param>
    /// <param name="single">Round to 24 bits instead of 53; the result is still returned as the exactly equal double.</param>
    /// <returns>The rounded magnitude; infinity on overflow, zero on underflow.</returns>
    internal static double Round(ReadOnlySpan<byte> digits, int exponent, bool single)
    {
        // The value lies in [10^(count - 1), 10^count) x 10^exponent.
        var count = digits.Length;
        if (count - 1L + exponent > (single ? 38 : 308))
        {
            return double.PositiveInfinity;
        }

        if (count + (long)exponent < (single ? -46 : -324))
        {
            return 0.0;
        }

        // The early exits bound the power of ten, so the operands need at most max(digits + 10^exponent, 10^-exponent) bits plus the shifts.
        var digitBits = BitsOfPowerOfTen(count);
        var maxBits = Math.Max(
            exponent >= 0 ? digitBits + BitsOfPowerOfTen(exponent) : digitBits,
            BitsOfPowerOfTen(-exponent)
        );
        var limbs = (maxBits >> 5) + ExtraLimbs;
        Span<uint> storage = stackalloc uint[limbs * 4];
        var numerator = storage.Slice(0, limbs);
        var denominator = storage.Slice(limbs, limbs);
        var dividend = storage.Slice(limbs * 2, limbs);
        var divisor = storage.Slice(limbs * 3, limbs);

        SetValue(numerator, digits);
        if (exponent >= 0)
        {
            // An integer: no division, the rounding is a shift.
            MultiplyByPowerOfTen(numerator, exponent);
            return RoundInteger(numerator, single);
        }

        SetValue(denominator, 1);
        MultiplyByPowerOfTen(denominator, -exponent);
        return RoundQuotient(numerator, denominator, dividend, divisor, single);
    }

    // An upper bound of the bits of 10^power: log2(10) < 217706 / 65536, plus one bit of slack.
    private static int BitsOfPowerOfTen(int power) => power <= 0 ? 1 : (int)((power * 217706L) >> 16) + 2;

    // The integer rounded to the precision of the type, ties to even: the same result as dividing it by one, without the division.
    private static double RoundInteger(ReadOnlySpan<uint> value, bool single)
    {
        var precision = single ? 24 : 53;
        var length = BitLength(value);
        if (length <= precision)
        {
            return Build(Bits(value, 0, length), 0);
        }

        var e = length - precision;
        var q = Bits(value, e, precision);
        var guard = Bits(value, e - 1, 1) != 0;
        if (guard && ((q & 1) != 0 || HasBitBelow(value, e - 1)))
        {
            q++;
        }

        if (q >> precision != 0)
        {
            q >>= 1;
            e++;
        }

        return e > (single ? 104 : 971) ? double.PositiveInfinity : Build(q, e);
    }

    // The count bits of the value from the bit at start up; count is at most 64.
    private static ulong Bits(ReadOnlySpan<uint> value, int start, int count)
    {
        ulong result = 0;
        for (var i = count - 1; i >= 0; i--)
        {
            var bit = start + i;
            result = (result << 1) | ((value[bit >> 5] >> (bit & 31)) & 1);
        }

        return result;
    }

    // Whether any bit below the given position is set.
    private static bool HasBitBelow(ReadOnlySpan<uint> value, int position)
    {
        var limb = position >> 5;
        if ((value[limb] & ((1U << (position & 31)) - 1)) != 0)
        {
            return true;
        }

        for (var i = limb - 1; i >= 0; i--)
        {
            if (value[i] != 0)
            {
                return true;
            }
        }

        return false;
    }

    private static double RoundQuotient(
        ReadOnlySpan<uint> numerator,
        ReadOnlySpan<uint> denominator,
        Span<uint> dividend,
        Span<uint> divisor,
        bool single
    )
    {
        var precision = single ? 24 : 53;
        var minExponent = single ? -149 : -1074;
        var maxExponent = single ? 104 : 971;

        var e = Math.Max(BitLength(numerator) - BitLength(denominator) - precision, minExponent);
        var q = Divide(numerator, denominator, e, precision, dividend, divisor, out var comparison);
        if (q >> precision != 0)
        {
            e++;
            q = Divide(numerator, denominator, e, precision, dividend, divisor, out comparison);
        }

        if (comparison > 0 || (comparison == 0 && (q & 1) != 0))
        {
            q++;
        }

        if (q >> precision != 0)
        {
            q >>= 1;
            e++;
        }

        return e > maxExponent ? double.PositiveInfinity : Build(q, e);
    }

    // floor(numerator / (denominator x 2^exponent)) for a quotient below 2^(precision + 1); comparison is the sign of remainder x 2 - divisor.
    private static ulong Divide(
        ReadOnlySpan<uint> numerator,
        ReadOnlySpan<uint> denominator,
        int exponent,
        int precision,
        Span<uint> dividend,
        Span<uint> divisor,
        out int comparison
    )
    {
        numerator.CopyTo(dividend);
        denominator.CopyTo(divisor);
        if (exponent >= 0)
        {
            ShiftLeft(divisor, exponent);
        }
        else
        {
            ShiftLeft(dividend, -exponent);
        }

        return Quotient(dividend, divisor, precision, out comparison);
    }

    private static ulong Quotient(Span<uint> dividend, Span<uint> divisor, int precision, out int comparison)
    {
        // Restoring division, one quotient bit per step, from the divisor shifted up by precision bits; the loop shifts it back.
        ShiftLeft(divisor, precision);
        ulong q = 0;
        for (var i = precision; i >= 0; i--)
        {
            q <<= 1;
            if (Compare(dividend, divisor) >= 0)
            {
                Subtract(dividend, divisor);
                q |= 1;
            }

            if (i > 0)
            {
                ShiftRightOne(divisor);
            }
        }

        // The divisor is back at its original value; twice the remainder against it decides rounding.
        ShiftLeft(dividend, 1);
        comparison = Compare(dividend, divisor);
        return q;
    }

    private static double Build(ulong q, int e)
    {
        if (q == 0)
        {
            return 0.0;
        }

        // Normalize to a 53-bit significand; only a double subnormal stays below the hidden bit.
        const ulong hiddenBit = 1UL << 52;
        while (q < hiddenBit && e > -1074)
        {
            q <<= 1;
            e--;
        }

        return BitConverter.Int64BitsToDouble((long)(q + ((ulong)(e + 1074) << 52)));
    }

    private static void SetValue(Span<uint> value, ulong number)
    {
        value[0] = (uint)number;
        value[1] = (uint)(number >> 32);
    }

    private static void MultiplyByPowerOfTen(Span<uint> value, int power)
    {
        var used = Used(value);
        while (power >= 9)
        {
            MultiplyBySmall(value, ref used, TenPow9);
            power -= 9;
        }

        var rest = 1U;
        for (var i = 0; i < power; i++)
        {
            rest *= 10;
        }

        if (rest != 1)
        {
            MultiplyBySmall(value, ref used, rest);
        }
    }

    // The decimal digits in chunks of nine: value = value x 10^chunk + chunkValue. The span starts zeroed.
    private static void SetValue(Span<uint> value, ReadOnlySpan<byte> digits)
    {
        var used = 0;
        for (var i = 0; i < digits.Length; )
        {
            var length = Math.Min(9, digits.Length - i);
            uint factor = 1;
            uint chunk = 0;
            for (var j = 0; j < length; j++)
            {
                factor *= 10;
                chunk = (chunk * 10) + digits[i + j];
            }

            MultiplyBySmall(value, ref used, factor, chunk);
            i += length;
        }
    }

    // The number of limbs up to the highest one that is not zero.
    private static int Used(ReadOnlySpan<uint> value)
    {
        var used = value.Length;
        while (used > 0 && value[used - 1] == 0)
        {
            used--;
        }

        return used;
    }

    // Only the used limbs take part; the carry out of the last one becomes the next used limb.
    private static void MultiplyBySmall(Span<uint> value, ref int used, uint factor, uint addend = 0)
    {
        ulong carry = addend;
        for (var i = 0; i < used; i++)
        {
            var product = (value[i] * (ulong)factor) + carry;
            value[i] = (uint)product;
            carry = product >> 32;
        }

        if (carry != 0)
        {
            value[used++] = (uint)carry;
        }
    }

    private static void ShiftLeft(Span<uint> value, int bits)
    {
        var limbs = bits >> 5;
        var rest = bits & 31;
        for (var i = value.Length - 1; i >= 0; i--)
        {
            var source = i - limbs;
            ulong word = source >= 0 ? value[source] : 0;
            if (rest != 0)
            {
                word = (word << rest) | (source >= 1 ? value[source - 1] >> (32 - rest) : 0);
            }

            value[i] = (uint)word;
        }
    }

    private static void ShiftRightOne(Span<uint> value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            var high = i + 1 < value.Length ? value[i + 1] << 31 : 0;
            value[i] = (value[i] >> 1) | high;
        }
    }

    private static int Compare(ReadOnlySpan<uint> left, ReadOnlySpan<uint> right)
    {
        for (var i = left.Length - 1; i >= 0; i--)
        {
            if (left[i] != right[i])
            {
                return left[i] > right[i] ? 1 : -1;
            }
        }

        return 0;
    }

    private static void Subtract(Span<uint> value, ReadOnlySpan<uint> other)
    {
        long borrow = 0;
        for (var i = 0; i < value.Length; i++)
        {
            var difference = value[i] - (long)other[i] - borrow;
            borrow = difference < 0 ? 1 : 0;
            value[i] = (uint)difference;
        }
    }

    private static int BitLength(ulong value)
    {
        var bits = 0;
        while (value != 0)
        {
            bits++;
            value >>= 1;
        }

        return bits;
    }

    private static int BitLength(ReadOnlySpan<uint> value)
    {
        for (var i = value.Length - 1; i >= 0; i--)
        {
            if (value[i] != 0)
            {
                return (i * 32) + BitLength(value[i]);
            }
        }

        return 0;
    }
}
