namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Flow30;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The string concatenation operator under XPath 4.0 (qt4cg/qtspecs commit f0c99407): an operand is any sequence of atomic items and
/// contributes the string values of all its items. XPath 3.1 and lower keep the type error for an operand with more than one item.
/// </summary>
public class Xpath4StringConcatTests
{
    [Test]
    [Arguments("'a' || ('b', 'c')", "string:abc")]
    [Arguments("('a', 'b') || 'c'", "string:abc")]
    [Arguments("('a', 'b') || ('c', 'd') || ()", "string:abcd")]
    [Arguments("'x' || (1 to 3) || 'y'", "string:x123y")]
    [Arguments("() || ()", "string:")]
    [Arguments("'a' || 'b'", "string:ab")]
    public async Task AnOperandWithSeveralItems_ContributesAllItems_InXPath40(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(query, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task AnOperandWithSeveralItems_RaisesXPTY0004_BeforeXPath40(
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code("'a' || ('b', 'c')", version)).IsEqualTo("XPTY0004");
        await Assert.That(MapFixture.Code("('a', 'b') || 'c'", version)).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task TrimSpace_OverAReplicatedPaddingAndAnItem_TrimsBothSides_InXPath40(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(MapFixture.Run("trim-space(replicate(' ', 3) || 'x' || replicate(' ', 3))", XPathVersion.V40))
            .IsEqualTo("string:x");
    }

    [Test]
    public async Task TheOperatorFunction_AcceptsOperandsWithSeveralItems_InXPath40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run("op('||')('a', ('b', 'c'))", XPathVersion.V40)).IsEqualTo("string:abc");
    }
}
