namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Floating;

using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Floating;

/// <summary>Forms with more than 19 significant digits round exactly like the runtime parser and report the errors of <see cref="XsdDecimal"/> (#654).</summary>
public class XsdFloatingLongFormTests
{
    private static string RandomLexical(Sequence random, int minExponent, int maxExponent)
    {
        var digits = random.Next(20, 4097);
        var builder = new StringBuilder(digits + 12);
        if (random.Next(4) == 0)
        {
            builder.Append('-');
        }

        for (var i = 0; i < digits; i++)
        {
            // Mostly zeros and nines make long runs that stress the sticky bit.
            var kind = random.Next(4);
            var digit = kind switch
            {
                0 => 0,
                1 => 9,
                _ => random.Next(10),
            };
            builder.Append((char)('0' + (i == 0 && digit == 0 ? 1 : digit)));
        }

        if (random.Next(2) == 0)
        {
            builder.Insert(builder.Length - random.Next(0, digits), '.');
            if (builder[^1] == '.')
            {
                builder.Append('0');
            }
        }

        if (random.Next(3) != 0)
        {
            builder
                .Append('E')
                .Append(random.Next(minExponent, maxExponent + 1).ToString(CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }

    private static async Task AssertEqualsRuntime(string lexical)
    {
        var expectedDouble = double.Parse(lexical, NumberStyles.Float, CultureInfo.InvariantCulture);
        var expectedSingle = float.Parse(lexical, NumberStyles.Float, CultureInfo.InvariantCulture);

        await Assert
            .That(BitConverter.DoubleToInt64Bits(XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11).Value))
            .IsEqualTo(BitConverter.DoubleToInt64Bits(expectedDouble));
        await Assert
            .That(BitConverter.SingleToInt32Bits(XsdFloatingPoint.ParseSingle(lexical, XsdVersion.V11).Value))
            .IsEqualTo(BitConverter.SingleToInt32Bits(expectedSingle));
    }

    // The exact decimal expansion of the midpoint between a double and its successor: (2m + 1) x 2^(e - 1).
    private static string Midpoint(double value, out int fractionDigits)
    {
        var bits = BitConverter.DoubleToInt64Bits(Math.Abs(value));
        var biased = (int)((bits >> 52) & 0x7FF);
        var mantissa = (BigInteger)(bits & 0xFFFFFFFFFFFFFL);
        var exponent = biased == 0 ? -1074 : biased - 1075;
        if (biased != 0)
        {
            mantissa += BigInteger.One << 52;
        }

        var doubled = (mantissa * 2) + 1;
        exponent--;
        if (exponent >= 0)
        {
            fractionDigits = 0;
            return (doubled << exponent).ToString(CultureInfo.InvariantCulture);
        }

        fractionDigits = -exponent;
        return (doubled * BigInteger.Pow(5, fractionDigits)).ToString(CultureInfo.InvariantCulture);
    }

    // Moves the decimal point: digits with fractionDigits places after the point, optional filler digits, and a power of ten.
    private static string Compose(string digits, int fractionDigits, string suffix) =>
        digits + suffix + "E" + (-fractionDigits).ToString(CultureInfo.InvariantCulture);

    [Test]
    public async Task Parse_OfRandomLongForms_EqualsTheRuntimeParser()
    {
#if !NET6_0_OR_GREATER
        Skip.Test("The pre-.NET 6 runtime parser is not correctly rounded, so it is no oracle.");
#endif
        var random = new Sequence(1654);
        for (var i = 0; i < 1500; i++)
        {
            await AssertEqualsRuntime(RandomLexical(random, -400, 400));
        }
    }

    [Test]
    public async Task Parse_OfRandomLongFormsNearTheRangeEdges_EqualsTheRuntimeParser()
    {
#if !NET6_0_OR_GREATER
        Skip.Test("The pre-.NET 6 runtime parser is not correctly rounded, so it is no oracle.");
#endif
        var random = new Sequence(2654);
        for (var i = 0; i < 600; i++)
        {
            // A 20 to 4096 digit mantissa with a point after the first digit sits near 10^exponent.
            var lexical = RandomLexical(random, 280, 330);
            await AssertEqualsRuntime(lexical);
            await AssertEqualsRuntime(RandomLexical(random, -340, -300));
            await AssertEqualsRuntime(RandomLexical(random, -60, 60));
        }
    }

    [Test]
    [Arguments(1.0)]
    [Arguments(0.1)]
    [Arguments(3.141592653589793)]
    [Arguments(9007199254740992.0)]
    [Arguments(1.7976931348623157E308)]
    [Arguments(2.2250738585072014E-308)]
    [Arguments(4.9E-324)]
    [Arguments(1E-310)]
    [Arguments(1E300)]
    [Arguments(123456.789)]
    [Arguments(0.000123)]
    public async Task Parse_OfTheExactMidpointBetweenTwoDoubles_EqualsTheRuntimeParser(double value)
    {
#if !NET6_0_OR_GREATER
        Skip.Test("The pre-.NET 6 runtime parser is not correctly rounded, so it is no oracle.");
#endif
        var digits = Midpoint(value, out var fraction);

        // Exactly halfway: ties to even.
        await AssertEqualsRuntime(Compose(digits, fraction, string.Empty));

        // A 1 at digit 801 or later is only a sticky difference, yet it breaks the tie upward.
        var padding = Math.Max(0, 800 - digits.Length);
        await AssertEqualsRuntime(Compose(digits, fraction - padding, new string('0', padding) + "1"));
        await AssertEqualsRuntime(Compose(digits, fraction - padding - 5, new string('0', padding + 5) + "1"));
        await AssertEqualsRuntime(Compose(digits, fraction - padding - 3000, new string('0', padding + 3000) + "1"));

        // One unit below the tie in the last digit, then nines: breaks the tie downward.
        var below = digits[..^1] + "4";
        await AssertEqualsRuntime(Compose(below, fraction - 800, new string('9', 800)));
        await AssertEqualsRuntime(Compose(below, fraction - 100, new string('9', 100)));
    }

    [Test]
    [Arguments(1.0f)]
    [Arguments(0.1f)]
    [Arguments(16777216.0f)]
    [Arguments(3.4028235E38f)]
    [Arguments(1.17549435E-38f)]
    [Arguments(1.4E-45f)]
    public async Task ParseSingle_OfTheExactMidpointBetweenTwoFloats_EqualsTheRuntimeParser(float value)
    {
#if !NET6_0_OR_GREATER
        Skip.Test("The pre-.NET 6 runtime parser is not correctly rounded, so it is no oracle.");
#endif
        var bits = BitConverter.SingleToInt32Bits(Math.Abs(value));
        var biased = (bits >> 23) & 0xFF;
        var mantissa = (BigInteger)(bits & 0x7FFFFF);
        var exponent = biased == 0 ? -149 : biased - 150;
        if (biased != 0)
        {
            mantissa += BigInteger.One << 23;
        }

        var doubled = (mantissa * 2) + 1;
        exponent--;
        string digits;
        int fraction;
        if (exponent >= 0)
        {
            fraction = 0;
            digits = (doubled << exponent).ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            fraction = -exponent;
            digits = (doubled * BigInteger.Pow(5, fraction)).ToString(CultureInfo.InvariantCulture);
        }

        await AssertEqualsRuntime(Compose(digits, fraction, string.Empty));
        var padding = Math.Max(0, 800 - digits.Length);
        await AssertEqualsRuntime(Compose(digits, fraction - padding, new string('0', padding) + "1"));
        await AssertEqualsRuntime(Compose(digits[..^1] + "4", fraction - 800, new string('9', 800)));
    }

    [Test]
    public async Task Parse_OfTwentyDigitsThatFitSixtyFourBits_EqualsTheRuntimeParser()
    {
        await AssertEqualsRuntime("18446744073709551615");
        await AssertEqualsRuntime("18446744073709551615.5E-3");
        await AssertEqualsRuntime("00000000000000000000000123456789012345678901234567890");
        await AssertEqualsRuntime("0.00000000000000000000000123456789012345678901234567890E-5");
        await AssertEqualsRuntime("123456789012345678900000000000000000000000");
        await AssertEqualsRuntime("123456789012345678901234567890E100000");
        await AssertEqualsRuntime("123456789012345678901234567890E-100000");
    }

    [Test]
    public async Task Parse_OfLongFormsWithManyZerosAround_IgnoresLeadingAndTrailingZeros()
    {
        var zeros = new string('0', 1500);
        await AssertEqualsRuntime(zeros + "1.5" + zeros);
        await AssertEqualsRuntime("0." + zeros + "12345678901234567890123");
        await AssertEqualsRuntime("12345678901234567890123." + zeros);
        await AssertEqualsRuntime("-" + zeros + "12345678901234567890123" + zeros + "E-3000");
        await Assert.That(XsdFloatingPoint.ParseDouble("-" + zeros + "." + zeros, XsdVersion.V11).Value).IsEqualTo(0.0);
    }

    [Test]
    public async Task Parse_OfLongFormsOutsideTheRange_OverflowsAndUnderflows()
    {
        var digits = "1" + new string('7', 799);
        await Assert
            .That(XsdFloatingPoint.ParseDouble(digits + "E-400", XsdVersion.V11).Value)
            .IsEqualTo(double.PositiveInfinity);
        await Assert
            .That(XsdFloatingPoint.ParseDouble("-" + digits + "E1000000", XsdVersion.V11).Value)
            .IsEqualTo(double.NegativeInfinity);
        await Assert.That(XsdFloatingPoint.ParseDouble(digits + "E-1200", XsdVersion.V11).Value).IsEqualTo(0.0);
        await Assert.That(XsdFloatingPoint.ParseSingle(digits + "E-900", XsdVersion.V11).Value).IsEqualTo(0.0f);
        await Assert
            .That(XsdFloatingPoint.ParseSingle(digits + "E-700", XsdVersion.V11).Value)
            .IsEqualTo(float.PositiveInfinity);
    }

    [Test]
    [Arguments("12345678901234567890.123.5")]
    [Arguments("12345678901234567890x")]
    [Arguments("12345678901234567890.")]
    [Arguments(".")]
    [Arguments("")]
    [Arguments("-")]
    [Arguments("+.")]
    [Arguments("123456789012345678901234567890E")]
    [Arguments("123456789012345678901234567890E+")]
    [Arguments("123456789012345678901234567890E1x")]
    [Arguments("1234567890123456789012345678.9.0E5")]
    [Arguments("E5")]
    [Arguments("--123456789012345678901234567890")]
    [Arguments("123456789012345678901234567890 ")]
    public async Task Parse_OfMalformedLongForms_ReportsTheErrorOfTheMantissaScan(string lexical)
    {
        ArgumentNullException.ThrowIfNull(lexical);
        var mantissa = lexical.Split('e', 'E')[0];
        var expected = XsdDecimal.Parse(mantissa);
        var actual = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11);

        if (expected.Success && !lexical.Contains('E', StringComparison.Ordinal))
        {
            await Assert.That(actual.Success).IsTrue();
            return;
        }

        await Assert.That(actual.Success).IsFalse();
        if (!expected.Success)
        {
            await Assert.That(actual.Error).IsEqualTo(expected.Error);
            await Assert.That(actual.ErrorOffset).IsEqualTo(expected.ErrorOffset);
        }
    }

    [Test]
    public async Task Parse_OfTheDigitCap_FailsAtTheSameOffsetAsXsdDecimal()
    {
        var atCap = new string('7', XsdDecimal.DefaultMaxDigits);
        var overCap = atCap + "7";
        var overCapFraction = atCap[..^10] + "." + atCap[^10..] + "9";

        await Assert.That(XsdFloatingPoint.ParseDouble(atCap + "E-4000", XsdVersion.V11).Success).IsTrue();
        foreach (
            var lexical in new[] { overCap, overCap + "E5", overCapFraction, "-" + overCap, "+" + overCapFraction }
        )
        {
            var expected = XsdDecimal.Parse(lexical.Split('E')[0]);
            var actual = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11);
            var single = XsdFloatingPoint.ParseSingle(lexical, XsdVersion.V11);

            await Assert.That(actual.Success).IsFalse();
            await Assert.That(actual.Error).IsEqualTo(DatatypeError.DigitCap);
            await Assert.That(actual.Error).IsEqualTo(expected.Error);
            await Assert.That(actual.ErrorOffset).IsEqualTo(expected.ErrorOffset);
            await Assert.That(single.ErrorOffset).IsEqualTo(expected.ErrorOffset);
        }
    }

    [Test]
    public async Task Parse_OfAMalformedMantissaBeforeAMalformedExponent_ReportsTheMantissaFirst()
    {
        var lexical = "12345678901234567890..5E+";
        var actual = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11);

        await Assert.That(actual.Error).IsEqualTo(DatatypeError.InvalidLexicalForm);
        await Assert.That(actual.ErrorOffset).IsEqualTo(XsdDecimal.Parse("12345678901234567890..5").ErrorOffset);
    }

    // A fixed xorshift sequence: the same lexical forms on every run and runtime.
    private sealed class Sequence
    {
        private ulong _state;

        internal Sequence(ulong seed) => _state = (seed * 0x9E3779B97F4A7C15UL) | 1;

        internal int Next(int minimum, int maximum)
        {
            _state ^= _state << 13;
            _state ^= _state >> 7;
            _state ^= _state << 17;
            return minimum + (int)((_state >> 11) % (ulong)(maximum - minimum));
        }

        internal int Next(int maximum) => Next(0, maximum);
    }
}
