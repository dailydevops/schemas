namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Numbers;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// A double below the normal range at the limit of precision: XPath 4.0 formats the exact value, so the smallest positive double is 4.9e-324
/// and not the shortest round-trip digit 5. Earlier versions keep the shortest digits.
/// </summary>
public class SubnormalDoubleTests
{
    [Test]
    [Arguments("double:4.9E-324", "0.0e0", "4.9e-324")]
    [Arguments("double:-4.9E-324", "0.0e0", "-4.9e-324")]
    [Arguments("double:4.9E-324", "0.000e0", "4.941e-324")]
    [Arguments("double:2.2250738585072014E-308", "0.0e0", "2.2e-308")]
    [Arguments("double:1E-300", "0.0e0", "1.0e-300")]
    [Arguments("double:0.1", "0.0000000000000000000", "0.1000000000000000000")]
    public async Task XPath40_FormatsTheExactValueOfASubnormalDouble(string value, string picture, string expected) =>
        await Assert
            .That(FormatNumberHarness.Run(XPathVersion.V40, XPathHostRequirements.None, value, picture, null, null))
            .IsEqualTo(expected);

    [Test]
    public async Task XPath31_KeepsTheShortestDigitsOfASubnormalDouble() =>
        await Assert.That(FormatNumberHarness.Xpath31("double:4.9E-324", "0.0e0")).IsEqualTo("5.0e-324");
}
