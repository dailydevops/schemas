namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Decimals;

using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;

public class XsdDecimalWideParseDifferentialTests
{
    [Test]
    [Arguments(39)]
    [Arguments(40)]
    [Arguments(77)]
    [Arguments(256)]
    [Arguments(257)]
    [Arguments(1000)]
    [Arguments(4000)]
    public async Task Parse_RandomDigitsBeyond38_MatchesBigIntegerParseAtEveryPointPosition(int significant)
    {
        var random = new Random(1297 + significant);
        var cases = 0;
        foreach (var leadingZeros in new[] { 0, 3 })
        {
            foreach (var trailingZeros in new[] { 0, 5 })
            {
                // Point before, inside (two spots), and after the significant digits, plus no point at all.
                foreach (var pointPosition in new[] { -1, 0, 1, significant / 2, significant - 1, significant })
                {
                    var digits = RandomSignificant(random, significant);
                    var text = new StringBuilder();
                    text.Append('0', leadingZeros).Append(digits).Append('0', trailingZeros);
                    var pointIndex = pointPosition < 0 ? -1 : leadingZeros + pointPosition;
                    var lexical = pointIndex < 0 ? text.ToString() : text.Insert(pointIndex, '.').ToString();
                    var negative = cases % 2 == 1;
                    if (negative)
                    {
                        lexical = "-" + lexical;
                    }

                    var result = XsdDecimal.Parse(lexical.AsSpan());

                    var fractionDigits = pointIndex < 0 ? 0 : leadingZeros + significant + trailingZeros - pointIndex;
                    var expectedMantissa = BigInteger.Parse(digits, CultureInfo.InvariantCulture);
                    expectedMantissa = negative ? -expectedMantissa : expectedMantissa;
                    await Assert.That(result.Success).IsTrue();
                    await Assert.That(result.Value.Mantissa).IsEqualTo(expectedMantissa);
                    await Assert.That(result.Value.Scale).IsEqualTo(fractionDigits - trailingZeros);
                    cases++;
                }
            }
        }
    }

    private static string RandomSignificant(Random random, int count)
    {
        var chars = new char[count];
        for (var i = 0; i < count; i++)
        {
            chars[i] = (char)('0' + random.Next(10));
        }

        // The first and last significant digits are nonzero by definition.
        chars[0] = (char)('1' + random.Next(9));
        chars[count - 1] = (char)('1' + random.Next(9));
        return new string(chars);
    }
}
