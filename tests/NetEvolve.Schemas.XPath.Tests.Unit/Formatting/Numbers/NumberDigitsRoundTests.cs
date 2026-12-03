namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Numbers;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Formatting.Numbers;

/// <summary>The rounding of the digits of a number to a maximum number of fraction digits, and the zeros that it leaves at the end.</summary>
public class NumberDigitsRoundTests
{
    [Test]
    [Arguments("12005", 1, 3, "12", 1)]
    [Arguments("12005", 1, 2, "12", 1)]
    [Arguments("12345", 1, 2, "123", 1)]
    [Arguments("12355", 1, 3, "1236", 1)]
    [Arguments("1295", 1, 2, "13", 1)]
    [Arguments("12995", 1, 3, "13", 1)]
    [Arguments("12501", 1, 1, "13", 1)]
    [Arguments("125", 1, 1, "12", 1)]
    [Arguments("135", 1, 1, "14", 1)]
    [Arguments("995", 1, 1, "1", 2)]
    [Arguments("9951", 1, 1, "1", 2)]
    [Arguments("5", 0, 0, "", 0)]
    [Arguments("51", 0, 0, "1", 1)]
    [Arguments("12", 1, 1, "12", 1)]
    [Arguments("12", 1, 5, "12", 1)]
    [Arguments("12", -3, 1, "", 0)]
    public async Task Round_GivesTheNearestDigits_WithoutTrailingZeros(
        string digits,
        int point,
        int maximumFraction,
        string expectedDigits,
        int expectedPoint
    )
    {
        var rounded = new NumberDigits(digits, point).Round(maximumFraction);

        await Assert.That(rounded.Digits).IsEqualTo(expectedDigits);
        await Assert.That(rounded.Point).IsEqualTo(expectedPoint);
    }
}
