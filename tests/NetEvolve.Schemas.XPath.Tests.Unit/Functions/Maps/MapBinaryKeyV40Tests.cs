namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static MapFixture;

/// <summary>
/// Under XPath 4.0 an <c>xs:hexBinary</c> and an <c>xs:base64Binary</c> value with the same octets are the same key and the same distinct value
/// (<c>op:same-key</c>, <c>fn:distinct-values</c>); XPath 3.1 keeps them apart.
/// </summary>
public class MapBinaryKeyV40Tests
{
    [Test]
    [Arguments("xs:hexBinary('ff')", "xs:base64Binary('/w==')", "boolean:True")]
    [Arguments("xs:hexBinary('')", "xs:base64Binary('')", "boolean:True")]
    [Arguments("xs:hexBinary('ff')", "xs:base64Binary('/g==')", "boolean:False")]
    [Arguments("xs:hexBinary('ff')", "xs:hexBinary('FF')", "boolean:True")]
    [Arguments("xs:hexBinary('ff')", "'ff'", "boolean:False")]
    public async Task TheKeys_InVersion40_AreTheSameKeyByOctets(
        string left,
        string right,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"map:contains(map {{ {left} : 1 }}, {right})", XPathVersion.V40)).IsEqualTo(expected);
        await Assert.That(Run($"map:contains(map {{ {right} : 1 }}, {left})", XPathVersion.V40)).IsEqualTo(expected);
        var size = expected == "boolean:True" ? "integer:1" : "integer:2";
        await Assert
            .That(Run($"map:size(map:merge((map:entry({left}, 1), map:entry({right}, 2))))", XPathVersion.V40))
            .IsEqualTo(size);
    }

    [Test]
    public async Task Get_AHexBinaryKeyByABase64BinaryKey_FindsTheEntry(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run("map:get(map:put(map {}, xs:hexBinary('ff'), 'TTT'), xs:base64Binary('/w=='))", XPathVersion.V40))
            .IsEqualTo("string:TTT");
    }

    [Test]
    public async Task Put_ABase64BinaryKeyWithTheOctetsOfAHexBinaryKey_ReplacesTheEntry(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Run(
                    "map:size(map:put(map:put(map {}, xs:hexBinary(''), true()), xs:base64Binary(''), false()))",
                    XPathVersion.V40
                )
            )
            .IsEqualTo("integer:1");
    }

    [Test]
    public async Task MapConstructor_WithAHexBinaryAndABase64BinaryKeyOfTheSameOctets_RaisesXQDY0137(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Code("map { xs:base64Binary(xs:hexBinary('03')) : 'a', xs:hexBinary('03') : 'b' }", XPathVersion.V40))
            .IsEqualTo("XQDY0137");
    }

    [Test]
    public async Task DistinctValues_InVersion40_TreatsTheTwoBinaryTypesWithTheSameOctetsAsOneValue(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Run(
                    "count(distinct-values((xs:base64Binary(xs:hexBinary('03')), xs:hexBinary('03'), xs:hexBinary('04'))))",
                    XPathVersion.V40
                )
            )
            .IsEqualTo("integer:2");
    }

    [Test]
    public async Task Version31_KeepsTheTwoBinaryTypesApart(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run("map:size(map:put(map:put(map {}, xs:hexBinary('ff'), 1), xs:base64Binary('/w=='), 2))"))
            .IsEqualTo("integer:2");
        await Assert
            .That(Run("count(distinct-values((xs:hexBinary('03'), xs:base64Binary('Aw=='))))"))
            .IsEqualTo("integer:2");
    }
}
