namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Floating;

using System;
using System.Globalization;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Floating;

/// <summary>
/// Forms of at most 19 significant digits whose exponent lies outside the exact-double window give the runtime parser's bits (#1002).
/// The forms sit next to the rounding boundaries, where a truncated multiplication would round the wrong way.
/// </summary>
public class XsdFloatingWideExponentTests
{
    [Test]
    [Arguments("1.7976931348623157E308")]
    [Arguments("-1.7976931348623157E308")]
    [Arguments("1.7976931348623158E308")]
    [Arguments("1.7976931348623159E308")]
    [Arguments("1.797693134862315807E308")]
    [Arguments("1.797693134862315808E308")]
    [Arguments("1.234567890123456789E-300")]
    [Arguments("2.2250738585072014E-308")]
    [Arguments("2.2250738585072011E-308")]
    [Arguments("2.225073858507201E-308")]
    [Arguments("4.9406564584124654E-324")]
    [Arguments("2.4703282292062328E-324")]
    [Arguments("2.4703282292062327E-324")]
    [Arguments("7.4109846876186982E-324")]
    [Arguments("1E-400")]
    [Arguments("1E400")]
    [Arguments("9999999999999999999E289")]
    [Arguments("9999999999999999999E-343")]
    [Arguments("1E308")]
    [Arguments("1E-307")]
    [Arguments("9007199254740993E-300")]
    [Arguments("9007199254740993E300")]
    [Arguments("9007199254740992E300")]
    [Arguments("9007199254740995E-120")]
    [Arguments("5E-324")]
    [Arguments("1E-342")]
    [Arguments("1E-343")]
    [Arguments("0.000000000000000001E-300")]
    [Arguments("100000000000000000000E-300")]
    public async Task Parse_OfWideExponentBoundaries_EqualsTheRuntimeParser(string lexical)
    {
#if !NET6_0_OR_GREATER
        Skip.Test("The pre-.NET 6 runtime parser is not correctly rounded, so it is no oracle.");
#endif
        var expected = double.Parse(lexical, NumberStyles.Float, CultureInfo.InvariantCulture);

        await Assert
            .That(BitConverter.DoubleToInt64Bits(XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11).Value))
            .IsEqualTo(BitConverter.DoubleToInt64Bits(expected));
    }

    [Test]
    public async Task Parse_OfRandomNineteenDigitFormsAcrossTheWholeRange_EqualsTheRuntimeParser()
    {
#if !NET6_0_OR_GREATER
        Skip.Test("The pre-.NET 6 runtime parser is not correctly rounded, so it is no oracle.");
#endif
        var state = 0x2545F4914F6CDD1DUL;
        for (var i = 0; i < 60000; i++)
        {
            state ^= state << 13;
            state ^= state >> 7;
            state ^= state << 17;
            var digits = 1 + (int)((state >> 8) % 19);
            var mantissa = (state >> 20) % (ulong)Math.Pow(10, Math.Min(digits, 18));
            var exponent = -345 + (int)((state >> 40) % 660);
            var lexical =
                (i % 5 == 0 ? "-" : string.Empty)
                + mantissa.ToString(CultureInfo.InvariantCulture)
                + "E"
                + exponent.ToString(CultureInfo.InvariantCulture);
            var expected = double.Parse(lexical, NumberStyles.Float, CultureInfo.InvariantCulture);

            await Assert
                .That(BitConverter.DoubleToInt64Bits(XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11).Value))
                .IsEqualTo(BitConverter.DoubleToInt64Bits(expected));
        }
    }

    [Test]
    public async Task Parse_OfNineteenDigitNeighboursOfExactMidpoints_EqualsTheRuntimeParser()
    {
#if !NET6_0_OR_GREATER
        Skip.Test("The pre-.NET 6 runtime parser is not correctly rounded, so it is no oracle.");
#endif
        // The exact midpoint of two neighbouring doubles, cut to 19 digits and moved by one unit in the last place, is the
        // closest a 19-digit form comes to a tie.
        var state = 0x9E3779B97F4A7C15UL;
        for (var i = 0; i < 4000; i++)
        {
            state ^= state << 13;
            state ^= state >> 7;
            state ^= state << 17;
            var exponent2 = -1000 + (int)((state >> 12) % 1990);
            var fraction = (state >> 30) & ((1UL << 52) - 1);
            var midpoint = (new BigInteger((1UL << 52) | fraction) * 2) + 1;
            var (digits, decimalExponent) = Decimal(midpoint, exponent2 - 1);
            if (digits.Length < 19)
            {
                continue;
            }

            var head = BigInteger.Parse(digits[..19], CultureInfo.InvariantCulture);
            for (var delta = -1; delta <= 1; delta++)
            {
                var lexical =
                    (head + delta).ToString(CultureInfo.InvariantCulture)
                    + "E"
                    + (decimalExponent + digits.Length - 19).ToString(CultureInfo.InvariantCulture);
                var expected = double.Parse(lexical, NumberStyles.Float, CultureInfo.InvariantCulture);

                await Assert
                    .That(BitConverter.DoubleToInt64Bits(XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11).Value))
                    .IsEqualTo(BitConverter.DoubleToInt64Bits(expected));
            }
        }
    }

    // mantissa * 2^exponent2 as exact decimal digits and a decimal exponent.
    private static (string Digits, int Exponent) Decimal(BigInteger mantissa, int exponent2)
    {
        if (exponent2 >= 0)
        {
            return ((mantissa << exponent2).ToString(CultureInfo.InvariantCulture), 0);
        }

        // mantissa / 2^k = mantissa * 5^k / 10^k
        var k = -exponent2;
        var scaled = mantissa * BigInteger.Pow(5, k);
        return (scaled.ToString(CultureInfo.InvariantCulture), -k);
    }
}
