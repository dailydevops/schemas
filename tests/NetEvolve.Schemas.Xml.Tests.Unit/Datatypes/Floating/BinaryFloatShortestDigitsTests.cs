namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Floating;

using System.Globalization;
using NetEvolve.Schemas.Xml.Datatypes.Floating;

/// <summary>The shortest digits of an integral value are the digits of the integer without trailing zeros.</summary>
public class BinaryFloatShortestDigitsTests
{
    private static (string Digits, int Exponent) Expected(ulong integer)
    {
        var text = integer.ToString(CultureInfo.InvariantCulture);
        return (text.TrimEnd('0'), text.Length - 1);
    }

    [Test]
    public async Task ShortestDigits_ForIntegersUpTo2Pow20_ReturnsTheIntegerDigits()
    {
        var failures = new List<string>();
        for (ulong i = 1; i <= 1 << 20; i++)
        {
            var digits = BinaryFloat.ShortestDigits(i, false, out var exponent);
            var (expectedDigits, expectedExponent) = Expected(i);
            if (digits != expectedDigits || exponent != expectedExponent)
            {
                failures.Add($"double {i}: {digits} e{exponent}");
            }

            if (i < 1 << 24)
            {
                digits = BinaryFloat.ShortestDigits(i, true, out exponent);
                if (digits != expectedDigits || exponent != expectedExponent)
                {
                    failures.Add($"float {i}: {digits} e{exponent}");
                }
            }
        }

        await Assert.That(failures).IsEmpty();
    }

    [Test]
    [Arguments(1UL, false)]
    [Arguments(10UL, false)]
    [Arguments(1200UL, false)]
    [Arguments(1000000000000000UL, false)]
    [Arguments(999999999999999UL, false)]
    [Arguments(9007199254740991UL, false)]
    [Arguments(9007199254740992UL, false)]
    [Arguments(9007199254740994UL, false)]
    [Arguments(16777215UL, true)]
    [Arguments(16777216UL, true)]
    [Arguments(16777218UL, true)]
    [Arguments(100000000UL, true)]
    public async Task ShortestDigits_AtTheBoundaries_RoundTripsTheValue(ulong magnitude, bool isFloat)
    {
        var value = (double)magnitude;
        var digits = BinaryFloat.ShortestDigits(value, isFloat, out var exponent);

        var text = digits[0] + (digits.Length > 1 ? "." + digits[1..] : "") + "E" + exponent;
        var parsed = double.Parse(text, CultureInfo.InvariantCulture);
        await Assert.That(isFloat ? (float)parsed : parsed).IsEqualTo(isFloat ? (float)value : value);

        if (magnitude < (isFloat ? 16777216UL : 9007199254740992UL))
        {
            var (expectedDigits, expectedExponent) = Expected(magnitude);
            await Assert.That(digits).IsEqualTo(expectedDigits);
            await Assert.That(exponent).IsEqualTo(expectedExponent);
        }
    }

    [Test]
    [Arguments(0.5, "5", -1)]
    [Arguments(1.5, "15", 0)]
    [Arguments(3.14159, "314159", 0)]
    public async Task ShortestDigits_ForNonIntegralValues_KeepsTheSearch(double value, string digits, int exponent)
    {
        var actual = BinaryFloat.ShortestDigits(value, false, out var actualExponent);

        await Assert.That(actual).IsEqualTo(digits);
        await Assert.That(actualExponent).IsEqualTo(exponent);
    }
}
