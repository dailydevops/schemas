namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.HostSeams;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Tests.Unit.Syntax.Extension;
using static NetEvolve.Schemas.XPath.Tests.Unit.Compilation.HostSeams.HostSeamFixture;

public class HostLoweringTests
{
    [Test]
    public async Task Compile_HostNodeOverXPathChild_LowersThroughTheExtendedRegistryAndTheChildKeepsItsXPathLowering()
    {
        var host = new HostNode(Span, Parse("1 + 2 * 3"));

        var result = Compile(host);

        await Assert.That(result.Success).IsTrue();
        await Assert.That(Run(result)).IsEqualTo("7");
    }

    [Test]
    public async Task Compile_NestedHostNodes_LowerOutsideIn()
    {
        var lowered = new List<string>();
        var host = new HostNode(Span, Parse("1"), new HostNode(Span, Parse("fn:count((1, 2, 3))")));

        var result = Compile(host, registry: ExtendedRegistry(lowered));

        await Assert.That(Run(result)).IsEqualTo("3");
        await Assert.That(lowered).IsEquivalentTo(["host", "host"]);
    }

    [Test]
    public async Task Compile_XPathParentOverHostNode_LowersTheParentWithTheXPathLoweringAndTheChildWithTheHostOne()
    {
        var tree = new SequenceExpression(Span, [new HostNode(Span, Parse("2 + 2")), Parse("10")]);

        var result = Compile(tree);

        await Assert.That(Run(result)).IsEqualTo("4,10");
    }

    [Test]
    public async Task Compile_HostNodeWithoutAnExtendedRegistry_ReportsNoLowering()
    {
        var result = Compile(
            new HostNode(Span, Parse("1")),
            registry: XPathEngine.CreateRegistry(XPathEngine.AllSlots)
        );

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Diagnostic.QName.LocalName).IsEqualTo("XP0002");
    }

    [Test]
    public async Task Compile_StaticErrorInXPathChildOfHostNode_IsReported()
    {
        var result = Compile(new HostNode(Span, Parse("$undefined")));

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPST0008");
    }

    [Test]
    public async Task Compile_PlainXPathTree_BehavesAsTheTextEntry()
    {
        var text = XPathExpression.TryCompile("(1 to 3)[. > 1]", null);

        var result = Compile(Parse("(1 to 3)[. > 1]"), XPathStaticContext20());

        await Assert.That(result.Success).IsTrue();
        await Assert.That(Run(result)).IsEqualTo("2,3");
        await Assert.That(text.Success).IsTrue();
    }

    private static NetEvolve.Schemas.XPath.Context.XPathStaticContext XPathStaticContext20() =>
        NetEvolve.Schemas.XPath.Context.XPathStaticContext.Default;
}
