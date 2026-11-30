namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Decimals;

using System;
using System.Globalization;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;

/// <summary>The digit count and the order of decimals whose magnitude does not fit 64 bits.</summary>
public class XsdDecimalBigDigitCountTests
{
    private static XsdDecimal Parse(string lexical) => XsdDecimal.Parse(lexical.AsSpan()).Value;

    [Test]
    public async Task TotalDigits_PowersOfTenAndNeighbors_AreTheLengthOfTheDecimalString(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var k = 19; k <= 1200; k++)
        {
            var power = BigInteger.Pow(10, k);
            foreach (var value in new[] { power - 1, power, power + 1 })
            {
                var text = value.ToString(CultureInfo.InvariantCulture);
                // Trailing zeros are stripped into the scale, so the expected count is of the digits that stay.
                var expected = text.Length;
                await Assert.That(Parse(text).TotalDigits).IsEqualTo(expected);
            }
        }
    }

    [Test]
    public async Task TotalDigits_PowersOfTwoAndNeighbors_AreTheLengthOfTheDecimalString(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var bits = 65; bits <= 6000; bits++)
        {
            var power = BigInteger.One << bits;
            foreach (var value in new[] { power - 1, power, power + 1 })
            {
                var text = value.ToString(CultureInfo.InvariantCulture);
                var parsed = Parse(text);
                await Assert.That(parsed.Mantissa).IsEqualTo(value);
                var digits = parsed.Mantissa.ToString(CultureInfo.InvariantCulture).Length;
                await Assert.That(parsed.TotalDigits).IsEqualTo(digits - parsed.Scale);
            }
        }
    }

    [Test]
    public async Task CompareTo_BigOperandsOfEqualAndDifferentExponents_AgreeWithTheExactComparison(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var random = new Random(1304);
        for (var i = 0; i < 4000; i++)
        {
            var left = RandomDecimal(random, out var leftValue, out var leftScale);
            var right = RandomDecimal(random, out var rightValue, out var rightScale);

            var expected = Compare(leftValue, leftScale, rightValue, rightScale);

            await Assert.That(left.CompareTo(right)).IsEqualTo(expected);
            await Assert.That(right.CompareTo(left)).IsEqualTo(-expected);
        }
    }

    private static int Compare(BigInteger left, int leftScale, BigInteger right, int rightScale)
    {
        var scale = Math.Max(leftScale, rightScale);
        var a = left * BigInteger.Pow(10, scale - leftScale);
        var b = right * BigInteger.Pow(10, scale - rightScale);
        return a.CompareTo(b);
    }

    private static XsdDecimal RandomDecimal(Random random, out BigInteger value, out int scale)
    {
        // Mix inline and big mantissas; scales of both signs push the exponent ranges together and apart.
        var digits = random.Next(1, 120);
        var chars = new char[digits];
        chars[0] = (char)('1' + random.Next(9));
        for (var i = 1; i < digits; i++)
        {
            chars[i] = (char)('0' + random.Next(10));
        }

        var text = new string(chars);
        value = BigInteger.Parse(text, CultureInfo.InvariantCulture);
        var fraction = random.Next(0, digits + 1);
        scale = fraction;
        var lexical = fraction == 0 ? text : text.Insert(digits - fraction, ".");
        var parsed = Parse(lexical);
        // Normalization strips trailing zeros of the fraction; compare against the normalized pair.
        value = parsed.Mantissa;
        scale = parsed.Scale;
        return parsed;
    }
}
