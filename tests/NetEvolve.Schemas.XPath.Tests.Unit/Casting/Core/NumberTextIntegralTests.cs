namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Core;

using System.Globalization;
using NetEvolve.Schemas.XPath.Casting.Core;

/// <summary>An integral double or float below one million is formatted as its digits.</summary>
public class NumberTextIntegralTests
{
    [Test]
    public async Task FormatFloating_ForIntegersBelowOneMillion_ReturnsTheDigits()
    {
        var failures = new List<string>();
        for (var i = 1; i < 1_000_000; i += i < 4096 ? 1 : 997)
        {
            var expected = i.ToString(CultureInfo.InvariantCulture);
            if (
                NumberText.FormatFloating(i, false) != expected
                || NumberText.FormatFloating(-i, false) != "-" + expected
            )
            {
                failures.Add($"double {i}");
            }

            if (NumberText.FormatFloating(i, true) != expected || NumberText.FormatFloating(-i, true) != "-" + expected)
            {
                failures.Add($"float {i}");
            }
        }

        await Assert.That(failures).IsEmpty();
    }

    [Test]
    [Arguments(1e6, false, "1.0E6")]
    [Arguments(999999.5, false, "999999.5")]
    [Arguments(-1e6, false, "-1.0E6")]
    [Arguments(1e6, true, "1.0E6")]
    [Arguments(0.5, false, "0.5")]
    [Arguments(100.0, false, "100")]
    [Arguments(-3.0, true, "-3")]
    public async Task FormatFloating_OutsideTheShortcut_KeepsTheForm(double value, bool isFloat, string expected) =>
        await Assert.That(NumberText.FormatFloating(value, isFloat)).IsEqualTo(expected);
}
