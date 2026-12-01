namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Floating;

using System;
using System.Globalization;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Decimals.Arithmetic;
using NetEvolve.Schemas.Xml.Datatypes.Floating;

/// <summary>The 128-bit scaling primitives of the rounding path agree with their portable bodies and with the runtime parser.</summary>
public class BinaryFloatPrimitivesTests
{
    private static ulong Next(ref ulong state)
    {
        state ^= state << 13;
        state ^= state >> 7;
        state ^= state << 17;
        return state;
    }

    [Test]
    [Arguments("0.30000000000000004")]
    [Arguments("0.10000000000000001")]
    [Arguments("12345678901234567E-17")]
    [Arguments("9007199254740993E-18")]
    [Arguments("1.7976931348623157E-5")]
    public async Task ParseDouble_WithSeventeenDigits_EqualsTheRuntimeParser(string lexical)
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
    public async Task ParseSingle_WithExponentsDownToMinusNineteen_EqualsTheRuntimeParser()
    {
#if !NET6_0_OR_GREATER
        Skip.Test("The pre-.NET 6 runtime parser is not correctly rounded, so it is no oracle.");
#endif
        for (var exponent = -19; exponent <= 19; exponent++)
        {
            foreach (var digits in new[] { "3", "3.4028235", "16777217", "9999999999999999999", "1.17549435" })
            {
                var lexical = digits + "E" + exponent.ToString(CultureInfo.InvariantCulture);
                var expectedSingle = float.Parse(lexical, NumberStyles.Float, CultureInfo.InvariantCulture);
                var expectedDouble = double.Parse(lexical, NumberStyles.Float, CultureInfo.InvariantCulture);

                await Assert
                    .That(BitConverter.SingleToInt32Bits(XsdFloatingPoint.ParseSingle(lexical, XsdVersion.V11).Value))
                    .IsEqualTo(BitConverter.SingleToInt32Bits(expectedSingle));
                await Assert
                    .That(BitConverter.DoubleToInt64Bits(XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11).Value))
                    .IsEqualTo(BitConverter.DoubleToInt64Bits(expectedDouble));
            }
        }
    }

    [Test]
    public async Task Multiply_EqualsThePortableBody()
    {
        var state = 0x1234567UL;
        for (var i = 0; i < 20000; i++)
        {
            var a = Next(ref state) >> (int)(Next(ref state) % 64);
            var b = Next(ref state) >> (int)(Next(ref state) % 64);
            BinaryFloat.Multiply(a, b, out var high, out var low);
            BinaryFloat.MultiplyPortable(a, b, out var expectedHigh, out var expectedLow);
            var exact = (BigInteger)a * b;

            await Assert.That(high).IsEqualTo(expectedHigh);
            await Assert.That(low).IsEqualTo(expectedLow);
            await Assert.That(((BigInteger)high << 64) | low).IsEqualTo(exact);
        }
    }

    [Test]
    public async Task Divide_EqualsThePortableBody()
    {
        var state = 0x7654321UL;
        for (var i = 0; i < 20000; i++)
        {
            var divisor = (Next(ref state) >> (int)(Next(ref state) % 63)) | 1;
            var low = Next(ref state);
            var high = (Next(ref state) >> (int)(Next(ref state) % 64)) % divisor; // keeps the quotient within 64 bits
            if (i % 5 == 0)
            {
                high = 0;
            }

            var quotient = BinaryFloat.Divide(high, low, divisor, out var remainder);
            var expectedQuotient = BinaryFloat.DividePortable(high, low, divisor, out var expectedRemainder);

            await Assert.That(quotient).IsEqualTo(expectedQuotient);
            await Assert.That(remainder).IsEqualTo(expectedRemainder);
        }
    }

    [Test]
    public async Task Bits_EqualsThePortableBody()
    {
        await Assert.That(BinaryFloat.Bits(0)).IsEqualTo(0);
        await Assert.That(BinaryFloat.Bits(ulong.MaxValue)).IsEqualTo(64);
        for (var shift = 0; shift < 64; shift++)
        {
            foreach (var value in new[] { 1UL << shift, (1UL << shift) | 1, (2UL << shift) - 1 })
            {
                await Assert.That(BinaryFloat.Bits(value)).IsEqualTo(BinaryFloat.BitsPortable(value));
            }
        }
    }

    [Test]
    public async Task BitLength_EqualsThePortableBody()
    {
        await Assert.That(BinaryFloat.BitLength(BigInteger.Zero)).IsEqualTo(0);
        var value = BigInteger.One;
        for (var i = 0; i < 300; i++)
        {
            await Assert.That(BinaryFloat.BitLength(value)).IsEqualTo(BinaryFloat.BitLengthPortable(value));
            await Assert.That(BinaryFloat.BitLength(value - 1)).IsEqualTo(BinaryFloat.BitLengthPortable(value - 1));
            value <<= 1;
        }
    }

    [Test]
    [Arguments(1234.0, "1234")]
    [Arguments(-1234.0, "-1234")]
    [Arguments(0.5, "0.5")]
    [Arguments(1024.0, "1024")]
    [Arguments(12345678.0, "12345678")]
    [Arguments(0.1, "0.1000000000000000055511151231257827021181583404541015625")]
    [Arguments(1e22, "10000000000000000000000")]
    [Arguments(4503599627370497.0, "4503599627370497")]
    [Arguments(2251799813685248.5, "2251799813685248.5")]
    [Arguments(0.000244140625, "0.000244140625")]
    public async Task FromDouble_OfIntegralAndBinaryFractionValues_IsExact(double value, string expected)
    {
        var result = DecimalArithmetic.FromDouble(value);

        await Assert.That(result.Value.ToString()).IsEqualTo(expected);
    }
}
