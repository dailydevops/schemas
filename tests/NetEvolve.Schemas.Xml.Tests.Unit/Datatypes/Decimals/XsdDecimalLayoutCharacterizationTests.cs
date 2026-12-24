namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Decimals;

using System;
using System.Globalization;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;

/// <summary>Pins the observable behavior of <see cref="XsdDecimal"/> around the 64-bit boundary, independent of its private layout.</summary>
public class XsdDecimalLayoutCharacterizationTests
{
    private static readonly BigInteger UlongMax = ulong.MaxValue;

    [Test]
    [Arguments("0", 0, 0, "0")]
    [Arguments("18446744073709551615", 1, 0, "18446744073709551615")]
    [Arguments("18446744073709551616", 1, 0, "18446744073709551616")]
    [Arguments("-18446744073709551615", -1, 0, "-18446744073709551615")]
    [Arguments("-18446744073709551616", -1, 0, "-18446744073709551616")]
    [Arguments("1844674407370955161.5", 1, 1, "1844674407370955161.5")]
    [Arguments("18446744073709551616.25", 1, 2, "18446744073709551616.25")]
    [Arguments("123456789012345678901234567890.5", 1, 1, "123456789012345678901234567890.5")]
    [Arguments("184467440737095516160", 1, -1, "184467440737095516160")]
    [Arguments("0.000000000000000000001", 1, 21, "0.000000000000000000001")]
    public async Task Parse_ReportsSignScaleAndCanonicalForm(string lexical, int sign, int scale, string canonical)
    {
        var result = XsdDecimal.Parse(lexical.AsSpan());

        _ = await Assert.That(result.Success).IsTrue();
        var value = result.Value;
        _ = await Assert.That(value.Sign).IsEqualTo(sign);
        _ = await Assert.That(value.Scale).IsEqualTo(scale);
        _ = await Assert.That(value.ToString()).IsEqualTo(canonical);
        _ = await Assert.That(value.TotalDigits).IsEqualTo(DigitsOf(value));
    }

    [Test]
    public async Task Default_IsZero()
    {
        var value = default(XsdDecimal);

        _ = await Assert.That(value.Sign).IsEqualTo(0);
        _ = await Assert.That(value.Scale).IsEqualTo(0);
        _ = await Assert.That(value.Mantissa).IsEqualTo(BigInteger.Zero);
        _ = await Assert.That(value.ToString()).IsEqualTo("0");
        _ = await Assert.That(value.TotalDigits).IsEqualTo(1);
        _ = await Assert.That(value).IsEqualTo(XsdDecimal.Zero);
        _ = await Assert.That(value.GetHashCode()).IsEqualTo(XsdDecimal.Zero.GetHashCode());
        _ = await Assert.That(value.CompareTo(new XsdDecimal(BigInteger.Zero, 5))).IsEqualTo(0);
        _ = await Assert.That(value.Equals(new XsdDecimal(BigInteger.Zero, -3))).IsTrue();
        _ = await Assert.That(value.Add(value)).IsEqualTo(default(XsdDecimal));
        _ = await Assert.That(value.Negate()).IsEqualTo(default(XsdDecimal));
    }

    [Test]
    public async Task Mantissa_RoundTripsAroundTheBoundary()
    {
        BigInteger[] mantissas =
        [
            UlongMax - 1,
            UlongMax,
            UlongMax + 1,
            UlongMax + 2,
            UlongMax * 10 + 1,
            BigInteger.Pow(10, 40) + 1,
            -(UlongMax),
            -(UlongMax + 1),
        ];

        foreach (var mantissa in mantissas)
        {
            var value = new XsdDecimal(mantissa, 3);

            _ = await Assert.That(value.Mantissa).IsEqualTo(mantissa);
            _ = await Assert.That(value.Scale).IsEqualTo(3);
            _ = await Assert.That(value.Sign).IsEqualTo(mantissa.Sign);
        }
    }

    [Test]
    public async Task Normalization_ReturnsInlineWhenStrippingZerosShrinksBelowTheBoundary()
    {
        // 2^64 * 10 strips to 2^64 (still large); (2^64 - 1) * 10^k strips to 2^64 - 1.
        var large = new XsdDecimal((UlongMax + 1) * 1000, 0);
        var small = new XsdDecimal(UlongMax * 1000, 0);

        _ = await Assert.That(large.Mantissa).IsEqualTo(UlongMax + 1);
        _ = await Assert.That(large.Scale).IsEqualTo(-3);
        _ = await Assert.That(small.Mantissa).IsEqualTo(UlongMax);
        _ = await Assert.That(small.Scale).IsEqualTo(-3);
        _ = await Assert.That(small.TryGetInlineMagnitude(out _)).IsTrue();
        _ = await Assert.That(large.TryGetInlineMagnitude(out _)).IsFalse();
    }

    [Test]
    public async Task Equality_AndHashCode_IgnoreTrailingZerosAcrossTheBoundary()
    {
        var a = XsdDecimal.Parse("18446744073709551616.5".AsSpan()).Value;
        var b = XsdDecimal.Parse("18446744073709551616.500".AsSpan()).Value;
        var c = XsdDecimal.Parse("18446744073709551616.6".AsSpan()).Value;
        var d = XsdDecimal.Parse("-18446744073709551616.5".AsSpan()).Value;
        var inlineA = XsdDecimal.Parse("18446744073709551615.5".AsSpan()).Value;
        var inlineB = XsdDecimal.Parse("18446744073709551615.50".AsSpan()).Value;

        _ = await Assert.That(a.Equals(b)).IsTrue();
        _ = await Assert.That(a.GetHashCode()).IsEqualTo(b.GetHashCode());
        _ = await Assert.That(a.Equals((object)b)).IsTrue();
        _ = await Assert.That(a.Equals(c)).IsFalse();
        _ = await Assert.That(a.Equals(d)).IsFalse();
        _ = await Assert.That(a.Equals(inlineA)).IsFalse();
        _ = await Assert.That(inlineA.Equals(inlineB)).IsTrue();
        _ = await Assert.That(inlineA.GetHashCode()).IsEqualTo(inlineB.GetHashCode());
        _ = await Assert.That(a.Equals(null)).IsFalse();
    }

    [Test]
    public async Task Hash_OfAnInlineValue_MatchesTheDocumentedCombination()
    {
        var value = new XsdDecimal(12345, 2);
        var expected = unchecked(
            (((((1 * 397) ^ 2) * 397) ^ 12345UL.GetHashCode()) * 397) ^ default(BigInteger).GetHashCode()
        );

        _ = await Assert.That(value.GetHashCode()).IsEqualTo(expected);
    }

    [Test]
    public async Task Hash_OfALargeValue_IncludesTheMagnitude()
    {
        var big = UlongMax + 1;
        var value = new XsdDecimal(big, 2);
        var expected = unchecked((((((1 * 397) ^ 2) * 397) ^ 0UL.GetHashCode()) * 397) ^ big.GetHashCode());

        _ = await Assert.That(value.GetHashCode()).IsEqualTo(expected);
    }

    [Test]
    public async Task CompareTo_OrdersAcrossTheBoundaryAndScales()
    {
        var values = new[]
        {
            XsdDecimal.Parse("-18446744073709551617".AsSpan()).Value,
            XsdDecimal.Parse("-18446744073709551615".AsSpan()).Value,
            XsdDecimal.Parse("-1.5".AsSpan()).Value,
            default,
            XsdDecimal.Parse("0.000000000000000000001".AsSpan()).Value,
            XsdDecimal.Parse("1844674407370955161.5".AsSpan()).Value,
            XsdDecimal.Parse("18446744073709551615".AsSpan()).Value,
            XsdDecimal.Parse("18446744073709551615.5".AsSpan()).Value,
            XsdDecimal.Parse("18446744073709551616".AsSpan()).Value,
            XsdDecimal.Parse("184467440737095516160".AsSpan()).Value,
            XsdDecimal.Parse("1844674407370955161600000000000000000000".AsSpan()).Value,
        };

        for (var i = 0; i < values.Length; i++)
        {
            for (var j = 0; j < values.Length; j++)
            {
                var expected = Math.Sign(i.CompareTo(j));

                _ = await Assert.That(Math.Sign(values[i].CompareTo(values[j]))).IsEqualTo(expected);
                _ = await Assert.That(values[i].Equals(values[j])).IsEqualTo(i == j);
            }
        }
    }

    [Test]
    public async Task Arithmetic_AcrossTheBoundary_MatchesTheBigIntegerReference()
    {
        var one = new XsdDecimal(1, 0);
        var max = new XsdDecimal(UlongMax, 0);
        var over = max.Add(one);

        _ = await Assert.That(over.Mantissa).IsEqualTo(UlongMax + 1);
        _ = await Assert.That(over.Subtract(one)).IsEqualTo(max);
        _ = await Assert.That(over.Negate().Negate()).IsEqualTo(over);
        _ = await Assert.That(over.Negate().Mantissa).IsEqualTo(-(UlongMax + 1));
        _ = await Assert.That(max.Multiply(max).Mantissa).IsEqualTo(UlongMax * UlongMax);
        _ = await Assert.That(over.Multiply(new XsdDecimal(5, 1)).Mantissa).IsEqualTo((UlongMax + 1) / 2);
        _ = await Assert.That(over.Add(new XsdDecimal(25, 2)).ToString()).IsEqualTo("18446744073709551616.25");
        _ = await Assert.That(over.Subtract(over)).IsEqualTo(default(XsdDecimal));
    }

    [Test]
    public async Task Format_OfLargeValues_IsCanonical()
    {
        var big = UlongMax + 1;

        _ = await Assert.That(new XsdDecimal(big, 0).ToString()).IsEqualTo("18446744073709551616");
        _ = await Assert.That(new XsdDecimal(big, 5).ToString()).IsEqualTo("184467440737095.51616");
        _ = await Assert.That(new XsdDecimal(big, 25).ToString()).IsEqualTo("0.0000018446744073709551616");
        _ = await Assert.That(new XsdDecimal(big, -3).ToString()).IsEqualTo("18446744073709551616000");
        _ = await Assert.That(new XsdDecimal(-big, 2).ToString()).IsEqualTo("-184467440737095516.16");
        _ = await Assert.That(new XsdDecimal(big, 0).TotalDigits).IsEqualTo(20);
        _ = await Assert.That(new XsdDecimal(big, 25).TotalDigits).IsEqualTo(25);
        _ = await Assert.That(new XsdDecimal(big, 25).FractionDigits).IsEqualTo(25);
    }

    [Test]
    public async Task Parse_WideForms_AgreeWithTheBigIntegerConstructor()
    {
        string[] lexicals =
        [
            "99999999999999999999",
            "-99999999999999999999.9",
            "123456789012345678901234567890123456789",
            "12345678901234567890123456789012345678901234567890.123",
            "00018446744073709551616",
            "18446744073709551615.000000000000000000000000000000000000000000",
            "18446744073709551616000000000000000000000000000000000000000000",
        ];

        foreach (var lexical in lexicals)
        {
            var parsed = XsdDecimal.Parse(lexical.AsSpan()).Value;
            var point = lexical.IndexOf('.', StringComparison.Ordinal);
            var scale = point < 0 ? 0 : lexical.Length - point - 1;
            var mantissa = BigInteger.Parse(
                lexical.Replace(".", "", StringComparison.Ordinal),
                CultureInfo.InvariantCulture
            );
            var expected = new XsdDecimal(mantissa, scale);

            _ = await Assert.That(parsed).IsEqualTo(expected);
            _ = await Assert.That(parsed.GetHashCode()).IsEqualTo(expected.GetHashCode());
            _ = await Assert.That(parsed.ToString()).IsEqualTo(expected.ToString());
            _ = await Assert.That(parsed.Mantissa).IsEqualTo(expected.Mantissa);
            _ = await Assert.That(parsed.Scale).IsEqualTo(expected.Scale);
        }
    }

    private static int DigitsOf(XsdDecimal value)
    {
        var digits = BigInteger.Abs(value.Mantissa).ToString(CultureInfo.InvariantCulture).Length;
        return value.Scale <= 0 ? digits - value.Scale : Math.Max(digits, value.Scale);
    }
}
