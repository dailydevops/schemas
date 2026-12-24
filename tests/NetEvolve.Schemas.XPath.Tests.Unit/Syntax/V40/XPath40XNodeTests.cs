namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The XPath 4.0 node test and item type <c>xnode()</c> (AnyXNodeType), which matches every XDM node.</summary>
public class XPath40XNodeTests
{
    [Test]
    [Arguments("xnode()", "AnyKindTest")]
    [Arguments("child::xnode()", "AnyKindTest")]
    [Arguments("a/xnode()", "AnyKindTest")]
    [Arguments("$x instance of xnode()", "KindItemType(AnyKindTest)")]
    [Arguments("$x instance of xnode()*", "KindItemType(AnyKindTest)")]
    [Arguments("$x treat as xnode()?", "KindItemType(AnyKindTest)")]
    public async Task Parse_XNode_InVersion40_YieldsTheAnyNodeTest(string text, string fragment) =>
        await Assert.That(Tree(text, XPathVersion.V40)).Contains(fragment);

    [Test]
    [Arguments("child::xnode()")]
    [Arguments("$x instance of xnode()")]
    public async Task Parse_XNode_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    public async Task Parse_XNodeStep_InVersion31_IsAnOrdinaryFunctionCall() =>
        await Assert.That(Tree("xnode()", XPathVersion.V31)).Contains("FunctionCall");

    [Test]
    [Arguments("a/xnode()", "a/node()")]
    [Arguments("a/b1/xnode()", "a/b1/node()")]
    [Arguments("descendant::xnode()", "descendant::node()")]
    [Arguments("descendant-or-self::xnode()", "descendant-or-self::node()")]
    [Arguments("a/@*/self::xnode()", "a/@*/self::node()")]
    [Arguments("a/b1/xnode()[2]", "a/b1/node()[2]")]
    public async Task Evaluate_XNode_SelectsTheSameNodesAsNode(string xnode, string node)
    {
        var expected = Run(node, "doc");

        await Assert.That(expected).IsNotEmpty();
        await Assert.That(Run(xnode, "doc")).IsEqualTo(expected);
    }

    [Test]
    [Arguments("1 instance of xnode()", "boolean:False")]
    [Arguments("'x' instance of xnode()", "boolean:False")]
    [Arguments("map { 'a': 1 } instance of xnode()", "boolean:False")]
    [Arguments("(1, 'x') instance of xnode()*", "boolean:False")]
    [Arguments("() instance of xnode()*", "boolean:True")]
    [Arguments("() instance of xnode()", "boolean:False")]
    [Arguments("1 instance of xnode()?", "boolean:False")]
    [Arguments("1 instance of (xnode() | xs:integer)", "boolean:True")]
    public async Task Evaluate_InstanceOfXNode_RejectsNonNodes(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("doc")]
    [Arguments("a")]
    [Arguments("id")]
    [Arguments("t1")]
    [Arguments("c")]
    [Arguments("pi")]
    public async Task Evaluate_SelfXNode_AcceptsEveryKindOfNode(string key)
    {
        await Assert.That(Run("self::xnode()", key)).IsEqualTo(key);
    }

    private static string Run(string expression, string context) => PathFixture.Render(Evaluate(expression, context));

    private static XdmSequence Evaluate(string expression, string context)
    {
        _ = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out _);
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                PathFixture.Statics,
                PathFixture.Registry(),
                out var compiled,
                out var diagnostic
            )
        )
        {
            throw new InvalidOperationException(diagnostic.Code);
        }

        using var evaluation = PathFixture.NewContext();
        evaluation.SetContextItem(XdmItem.FromNode(PathFixture.Node(context)));
        return compiled!.Evaluate(evaluation);
    }
}
