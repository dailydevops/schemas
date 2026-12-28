namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A leading slash that meets an item that is not a node, a map or an array raises XPTY0004 under XPath 4.0, where earlier versions
/// raise XPTY0020 (XPath 4.0, absolute path expressions, "Otherwise, a type error is raised"; #3152).
/// </summary>
public class LeadingSlashTypeErrorTests
{
    [Test]
    [Arguments("fn { / }(1)")]
    [Arguments("fn { /a }(1)")]
    [Arguments("fn { //a }(1)")]
    [Arguments("1 ! /")]
    [Arguments("1 ! /a")]
    [Arguments("1 ! //a")]
    public async Task LeadingSlash_OnAnAtomicItemUnderXPath40_RaisesXPTY0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("/")]
    [Arguments("/a")]
    [Arguments("//a")]
    public async Task LeadingSlash_OnAnAtomicContextItemUnderXPath40_RaisesXPTY0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var code = MapFixture.Code(expression, XPathVersion.V40, XdmItem.FromInteger(1));

        await Assert.That(code).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("/", XPathVersion.V20)]
    [Arguments("/a", XPathVersion.V30)]
    [Arguments("//a", XPathVersion.V31)]
    public async Task LeadingSlash_OnAnAtomicContextItemBeforeXPath40_RaisesXPTY0020(
        string expression,
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var code = MapFixture.Code(expression, version, XdmItem.FromInteger(1));

        await Assert.That(code).IsEqualTo("XPTY0020");
    }
}
