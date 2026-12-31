namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// An axis step whose context item is an atomic value raises XPTY0004 under XPath 4.0, where earlier versions raise XPTY0020
/// (XPath 4.0, axis steps; the QT4 cases of prod-AxisStep and misc-CombinedErrorCodes).
/// </summary>
public class AxisStepAtomicContextErrorTests
{
    [Test]
    [Arguments("child::text()")]
    [Arguments("..")]
    [Arguments("@a")]
    [Arguments("//b")]
    [Arguments("descendant::node()")]
    [Arguments("b/c")]
    public async Task AxisStep_OnAnAtomicContextItemUnderXPath40_RaisesXPTY0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var code = MapFixture.Code(expression, XPathVersion.V40, XdmItem.FromInteger(1));

        await Assert.That(code).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("123[..]")]
    [Arguments("20[child::text()]")]
    [Arguments("(1, 2)[text()]")]
    public async Task AxisStep_InAPredicateOverAnAtomicItemUnderXPath40_RaisesXPTY0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("child::text()", XPathVersion.V20)]
    [Arguments("..", XPathVersion.V30)]
    [Arguments("//b", XPathVersion.V31)]
    [Arguments("descendant::node()", XPathVersion.V31)]
    public async Task AxisStep_OnAnAtomicContextItemBeforeXPath40_RaisesXPTY0020(
        string expression,
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var code = MapFixture.Code(expression, version, XdmItem.FromInteger(1));

        await Assert.That(code).IsEqualTo("XPTY0020");
    }

    [Test]
    [Arguments("123[..]")]
    [Arguments("20[child::text()]")]
    public async Task AxisStep_InAPredicateOverAnAtomicItemBeforeXPath40_RaisesXPTY0020(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V31)).IsEqualTo("XPTY0020");
    }
}
