namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Decimals.Arithmetic;

using System;
using System.Collections.Generic;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Decimals.Arithmetic;

/// <summary>Compares <see cref="DecimalArithmetic.Divide"/> with a BigInteger reference over boundary and random operands.</summary>
public class DecimalArithmeticDivideDifferentialTests
{
    private static readonly int[] FractionDigitsSet = [-5, -1, 0, 1, 2, 5, 10, 18, 19, 20, 25, 30];

    [Test]
    public async Task Divide_InlineAndBoundaryOperands_MatchBigIntegerReference()
    {
        string? mismatch = null;
        var operands = Operands();
        foreach (var dividend in operands)
        {
            foreach (var divisor in operands)
            {
                foreach (var fractionDigits in FractionDigitsSet)
                {
                    mismatch ??= Compare(dividend, divisor, fractionDigits);
                }
            }
        }

        await Assert.That(mismatch).IsNull();
    }

    [Test]
    public async Task Divide_RandomInlineOperands_MatchBigIntegerReference()
    {
        var random = new Random(1290);
        string? mismatch = null;
        for (var i = 0; i < 20000 && mismatch is null; i++)
        {
            var dividend = new XsdDecimal(RandomMantissa(random), random.Next(-3, 25));
            var divisor = new XsdDecimal(RandomMantissa(random), random.Next(-3, 25));
            mismatch = Compare(dividend, divisor, random.Next(-3, 30));
        }

        await Assert.That(mismatch).IsNull();
    }

    [Test]
    public async Task Divide_TiesRoundHalfToEvenInBothDirections()
    {
        // 1 / 8 = 0.125 -> 0.12 ; 3 / 8 = 0.375 -> 0.38 ; negatives mirror.
        var one = new XsdDecimal(1, 0);
        var three = new XsdDecimal(3, 0);
        var eight = new XsdDecimal(8, 0);

        await Assert.That(DecimalArithmetic.Divide(one, eight, 2).Value).IsEqualTo(new XsdDecimal(12, 2));
        await Assert.That(DecimalArithmetic.Divide(three, eight, 2).Value).IsEqualTo(new XsdDecimal(38, 2));
        await Assert
            .That(DecimalArithmetic.Divide(new XsdDecimal(-1, 0), eight, 2).Value)
            .IsEqualTo(new XsdDecimal(-12, 2));
        await Assert
            .That(DecimalArithmetic.Divide(three, new XsdDecimal(-8, 0), 2).Value)
            .IsEqualTo(new XsdDecimal(-38, 2));
    }

    [Test]
    public async Task Divide_BenchmarkOperands_ReturnExpectedQuotients()
    {
        var typical = DecimalArithmetic.Divide(new XsdDecimal(123456789, 4), new XsdDecimal(375, 2)).Value;
        var shortQuotient = DecimalArithmetic.Divide(new XsdDecimal(15, 1), new XsdDecimal(375, 2)).Value;

        await Assert.That(typical).IsEqualTo(new XsdDecimal(new BigInteger(329218104), 5));
        await Assert.That(shortQuotient).IsEqualTo(new XsdDecimal(4, 1));
    }

    [Test]
    public async Task Divide_ExponentBeyondIntRange_ReportsOverflow()
    {
        var result = DecimalArithmetic.Divide(new XsdDecimal(1, 0), new XsdDecimal(3, 5), int.MaxValue);

        await Assert.That(result.Error).IsEqualTo(DatatypeError.Overflow);
    }

    private static string? Compare(XsdDecimal dividend, XsdDecimal divisor, int fractionDigits)
    {
        var actual = DecimalArithmetic.Divide(dividend, divisor, fractionDigits);
        var expected = Reference(dividend, divisor, fractionDigits);
        if (actual.Error != expected.Error)
        {
            return $"{dividend} / {divisor} @ {fractionDigits}: error {actual.Error} vs {expected.Error}";
        }

        if (actual.Error != DatatypeError.None)
        {
            return null;
        }

        var a = actual.Value;
        var e = expected.Value;
        return a == e && a.Scale == e.Scale && a.Sign == e.Sign && a.GetHashCode() == e.GetHashCode()
            ? null
            : $"{dividend} / {divisor} @ {fractionDigits}: {a} (scale {a.Scale}) vs {e} (scale {e.Scale})";
    }

    // The old implementation.
    private static ArithmeticResult<XsdDecimal> Reference(XsdDecimal dividend, XsdDecimal divisor, int fractionDigits)
    {
        if (divisor.Sign == 0)
        {
            return new ArithmeticResult<XsdDecimal>(DatatypeError.DivisionByZero);
        }

        if (dividend.Sign == 0)
        {
            return new ArithmeticResult<XsdDecimal>(XsdDecimal.Zero);
        }

        var exponent = (long)fractionDigits + divisor.Scale - dividend.Scale;
        var numerator = dividend.Mantissa;
        var denominator = divisor.Mantissa;
        if (exponent >= 0)
        {
            if (exponent > int.MaxValue)
            {
                return new ArithmeticResult<XsdDecimal>(DatatypeError.Overflow);
            }

            numerator *= BigInteger.Pow(10, (int)exponent);
        }
        else
        {
            if (-exponent > int.MaxValue)
            {
                return new ArithmeticResult<XsdDecimal>(DatatypeError.Overflow);
            }

            denominator *= BigInteger.Pow(10, (int)-exponent);
        }

        var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
        var comparison = (BigInteger.Abs(remainder) * 2).CompareTo(BigInteger.Abs(denominator));
        if (comparison > 0 || (comparison == 0 && !quotient.IsEven))
        {
            quotient += numerator.Sign * denominator.Sign;
        }

        try
        {
            return new ArithmeticResult<XsdDecimal>(new XsdDecimal(quotient, fractionDigits));
        }
        catch (OverflowException)
        {
            return new ArithmeticResult<XsdDecimal>(DatatypeError.Overflow);
        }
    }

    private static BigInteger RandomMantissa(Random random)
    {
        var bits = random.Next(1, 66);
        var bytes = new byte[10];
        random.NextBytes(bytes);
        var value = new BigInteger(bytes, isUnsigned: true) & ((BigInteger.One << bits) - 1);
        value = value.IsZero ? BigInteger.One : value;
        return random.Next(2) == 0 ? value : -value;
    }

    private static List<XsdDecimal> Operands()
    {
        var mantissas = new List<BigInteger>
        {
            0,
            1,
            2,
            3,
            7,
            8,
            125,
            375,
            12345,
            123456789,
            ulong.MaxValue,
            ulong.MaxValue - 1,
            (BigInteger)ulong.MaxValue + 1,
            BigInteger.One << 63,
            BigInteger.Pow(10, 19),
            BigInteger.Pow(10, 19) - 1,
            BigInteger.Pow(10, 25) + 7,
        };
        var result = new List<XsdDecimal>();
        foreach (var mantissa in mantissas)
        {
            foreach (var scale in new[] { -3, 0, 1, 4, 19, 22 })
            {
                result.Add(new XsdDecimal(mantissa, scale));
                result.Add(new XsdDecimal(-mantissa, scale));
            }
        }

        return result;
    }
}
