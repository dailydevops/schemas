namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Lookup;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// XPath 4.0: a decimal key with an integer value selects the member of an array at that position, as the integer does. A decimal
/// with a fractional part, a double, and every key under XPath 3.1 and lower keep raising XPTY0004.
/// </summary>
public class DecimalKeyLookupTests
{
    private const string Arrays = "(['a', 'b', 'c'], ['b', 'c', 'd'], ['e', 'f', 'b'])";

    [Test]
    [Arguments("['a', 'b', 'c']?1.0", "string:a")]
    [Arguments("['a', 'b', 'c']?(2.0)", "string:b")]
    [Arguments("['a', 'b', 'c']?(1.0, 3.0)", "string:a, string:c")]
    [Arguments("['a', 'b', 'c']?(1, 2.0)", "string:a, string:b")]
    [Arguments("['a', 'b', 'c']?(3.00)", "string:c")]
    [Arguments(Arrays + "?1.0", "string:a, string:b, string:e")]
    [Arguments(Arrays + "?(1.0)", "string:a, string:b, string:e")]
    [Arguments(Arrays + "[.?1.0 = 'a'] ! .?1", "string:a")]
    [Arguments(Arrays + "[.?(1.0) = 'a'] ! .?1", "string:a")]
    [Arguments(Arrays + "[?1.0 = 'a'] ! ?1", "string:a")]
    [Arguments(Arrays + "[?(1.0) = 'a'] ! ?1", "string:a")]
    [Arguments("let $two := 2 return (if ($two lt 0) then {'a': 1} else ['a'])?((1.9 + 0.1) div $two)", "string:a")]
    public async Task ADecimalKeyWithAnIntegerValue_SelectsTheMember_InVersion40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("['a', 'b']?1.5")]
    [Arguments("['a', 'b']?(1.5)")]
    [Arguments("['a', 'b']?(1.0e0)")]
    [Arguments("['a', 'b']?(xs:float(1))")]
    [Arguments("['a', 'b']?(1.0000000000000000000000000001)")]
    public async Task ADecimalKeyWithAFractionOrAnotherType_IsXPTY0004_InVersion40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("['a', 'b']?3.0")]
    [Arguments("['a', 'b']?0.0")]
    [Arguments("['a', 'b']?(-1.0)")]
    [Arguments("['a', 'b']?(100000000000000000000000000000000000000.0)")]
    public async Task ADecimalKeyWithAnIntegerValueOutOfBounds_IsFOAY0001_InVersion40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("FOAY0001");
    }

    [Test]
    [Arguments("{ 1: 'x' }?1.0")]
    [Arguments("{ 1: 'x' }?(1.0)")]
    public async Task ADecimalKeyOnAMap_MatchesTheEqualIntegerKey_AsBefore(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(expression, XPathVersion.V40)).IsEqualTo("string:x");
    }

    [Test]
    [Arguments("['a', 'b']?(1.0)")]
    [Arguments("['a', 'b']?(2.0)")]
    public async Task ADecimalKeyOnAnArray_IsXPTY0004_InVersion31(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V31)).IsEqualTo("XPTY0004");
    }
}
