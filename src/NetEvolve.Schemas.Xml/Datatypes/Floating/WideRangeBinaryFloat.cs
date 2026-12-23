#if NET
namespace NetEvolve.Schemas.Xml.Datatypes.Floating;

using System;
using System.Runtime.CompilerServices;

/// <summary>
/// Allocation-free rounding of <c>mantissa x 10^exponent</c> to a double for a 64-bit mantissa and a decimal exponent from
/// <see cref="PowerOfFiveTable.MinExponent"/> to <see cref="PowerOfFiveTable.MaxExponent"/>, the range that <see cref="BinaryFloat.TryRound"/> leaves to the runtime parser.
/// </summary>
/// <remarks>
/// The mantissa is shifted to 64 significant bits and multiplied by a truncated 128-bit power of five, which gives a 192-bit lower bound
/// of the exact product; adding the mantissa gives an upper bound, because the truncation error of the power is below one unit of its
/// last bit. Rounding is monotonic, so when the lower and the upper bound round to the same 53-bit value, that is the correctly rounded
/// result (ties to even). Otherwise, and for subnormal or overflowing results, the method gives up and the caller uses the runtime parser.
/// The results are identical to the runtime parser's; a differential test pins that.
/// </remarks>
internal static class WideRangeBinaryFloat
{
    private const int Precision = 53;
    private const int MinNormalExponent = -1022;
    private const int MaxNormalExponent = 1023;

    /// <summary>Rounds <c>mantissa x 10^exponent</c> to the nearest double, ties to even.</summary>
    /// <param name="mantissa">The positive mantissa.</param>
    /// <param name="exponent">The decimal exponent.</param>
    /// <param name="result">The rounded magnitude.</param>
    /// <returns><see langword="false"/> when the exponent is outside the table, the result is subnormal or overflows, or the truncation could change the rounding.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool TryRound(ulong mantissa, int exponent, out double result)
    {
        result = 0.0;
        if (mantissa == 0 || exponent < PowerOfFiveTable.MinExponent || exponent > PowerOfFiveTable.MaxExponent)
        {
            return false;
        }

        var shift = System.Numerics.BitOperations.LeadingZeroCount(mantissa);
        var word = mantissa << shift;
        var index = (exponent - PowerOfFiveTable.MinExponent) * 2;
        var table = PowerOfFiveTable.Words;
        var high = table[index];
        var low = table[index + 1];

        // 192-bit product word * (high:low) as p2:p1:p0.
        var p2 = Math.BigMul(word, high, out var highLow);
        var p0Carry = Math.BigMul(word, low, out var p0);
        var p1 = highLow + p0Carry;
        if (p1 < highLow)
        {
            p2++;
        }

        // The binary exponent of the product's lowest bit: the power of five, then the decimal exponent's own factor of two, less the shift.
        var binaryExponent = BinaryExponentOfPower(exponent) + exponent - shift;

        // The upper bound adds one unit of the power's last bit, which is the (normalized) mantissa.
        var u0 = p0 + word;
        var u1 = p1;
        var u2 = p2;
        if (u0 < p0)
        {
            u1++;
            if (u1 == 0)
            {
                u2++;
                if (u2 == 0)
                {
                    return false;
                }
            }
        }

        RoundTo53(p2, p1, p0, binaryExponent, out var lowerMantissa, out var lowerExponent);
        RoundTo53(u2, u1, u0, binaryExponent, out var upperMantissa, out var upperExponent);
        if (lowerMantissa != upperMantissa || lowerExponent != upperExponent)
        {
            return false;
        }

        if (lowerExponent < MinNormalExponent || lowerExponent > MaxNormalExponent)
        {
            return false;
        }

        result = BitConverter.Int64BitsToDouble(
            ((long)(lowerExponent + 1023) << 52) | (long)(lowerMantissa & ((1UL << 52) - 1))
        );
        return true;
    }

    // The exponent of the lowest bit of the table's 128-bit significand of 5^q. floor(n * log2(5)) is the bit length of 5^n less one;
    // the fixed-point constant 152170 / 2^16 gives it exactly for every n up to 400 (the test checks the whole table).
    private static int BinaryExponentOfPower(int q) =>
        q >= 0 ? ((q * 152_170) >> 16) - 127 : -(127 + (((-q * 152_170) >> 16) + 1));

    // Rounds the 192-bit value p2:p1:p0 x 2^binaryExponent to 53 bits (ties to even). The exponent is the unbiased one of the leading bit.
    private static void RoundTo53(
        ulong p2,
        ulong p1,
        ulong p0,
        int binaryExponent,
        out ulong mantissa,
        out int exponent
    )
    {
        // The product of two normalized operands has its leading bit at position 191 or 190.
        var top = (p2 >> 63) != 0 ? 191 : 190;
        var drop = top - (Precision - 1) - 128; // bits of p2 that fall below the 53-bit mantissa: 11 or 10
        mantissa = p2 >> drop;
        var roundBit = ((p2 >> (drop - 1)) & 1) != 0;
        var sticky = (p2 & ((1UL << (drop - 1)) - 1)) != 0 || p1 != 0 || p0 != 0;
        exponent = top + binaryExponent;
        if (roundBit && (sticky || (mantissa & 1) != 0))
        {
            mantissa++;
            if (mantissa == 1UL << Precision)
            {
                mantissa >>= 1;
                exponent++;
            }
        }
    }
}
#endif
