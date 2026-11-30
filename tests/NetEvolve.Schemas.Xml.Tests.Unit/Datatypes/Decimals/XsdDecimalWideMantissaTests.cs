namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Decimals;

using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;

/// <summary>Pins the mantissa and scale of long decimal forms against an independent reference.</summary>
public class XsdDecimalWideMantissaTests
{
    [Test]
    public async Task Parse_RandomLongDigitStrings_MatchReferenceMantissaAndScale()
    {
        var random = new Random(1297);
        var lengths = new[] { 39, 40, 41, 57, 58, 59, 80, 255, 256, 257, 400, 1024, 4096 };
        string? mismatch = null;

        foreach (var length in lengths)
        {
            for (var round = 0; round < 12 && mismatch is null; round++)
            {
                var digits = new StringBuilder(length);
                for (var i = 0; i < length; i++)
                {
                    // Zero-heavy rounds exercise leading and trailing zeros.
                    var zero = round % 3 == 0 && random.Next(4) == 0;
                    digits.Append(zero ? '0' : (char)('0' + random.Next(10)));
                }

                if (round % 4 == 1)
                {
                    digits[0] = '0';
                    digits[1] = '0';
                }

                if (round % 4 == 2)
                {
                    digits[length - 1] = '0';
                    digits[length - 2] = '0';
                }

                // The point goes before, inside (every class), and after the digits; the sign alternates.
                var points = new[] { 0, 1, length / 2, length - 1, length };
                var point = points[round % points.Length];
                var lexical =
                    (round % 2 == 0 ? "-" : "")
                    + digits.ToString(0, point)
                    + (point < length || round % 5 == 0 ? "." : "")
                    + digits.ToString(point, length - point);

                mismatch = Compare(lexical, digits.ToString(), length - point, round % 2 == 0);
            }
        }

        await Assert.That(mismatch).IsNull();
    }

    private static string? Compare(string lexical, string digits, int fraction, bool negative)
    {
        var result = XsdDecimal.Parse(lexical.AsSpan(), int.MaxValue);
        if (!result.Success)
        {
            return $"rejected: {lexical}";
        }

        var expected = BigInteger.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
        var scale = fraction;
        while (!expected.IsZero && expected % 10 == 0)
        {
            expected /= 10;
            scale--;
        }

        if (negative)
        {
            expected = -expected;
        }

        var value = result.Value;
        return expected.IsZero ? (value.Mantissa.IsZero ? null : $"not zero: {lexical}")
            : value.Mantissa == expected && value.Scale == scale ? null
            : $"mismatch: {lexical}";
    }
}
