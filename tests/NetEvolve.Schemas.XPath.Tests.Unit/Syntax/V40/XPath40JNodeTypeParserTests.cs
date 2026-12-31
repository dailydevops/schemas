namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>
/// The XPath 4.0 item type <c>jnode(...)</c> (JNodeType; qt4cg/qtspecs commit f0c99407): every form of the grammar, on synthetic names.
/// </summary>
public class XPath40JNodeTypeParserTests
{
    [Test]
    [Arguments("$x instance of jnode()", "JNodeType<KeySelector=None>")]
    [Arguments("$x instance of jnode(*)", "JNodeType<KeySelector=Any>")]
    [Arguments("$x instance of jnode(())", "JNodeType<KeySelector=Root>")]
    [Arguments("$x instance of jnode('k')", "JNodeType<KeySelector=Constant>(StringLiteral<Value=k>)")]
    [Arguments("$x instance of jnode(k)", "JNodeType<KeySelector=Constant>(StringLiteral<Value=k>)")]
    [Arguments("$x instance of jnode(3)", "JNodeType<KeySelector=Constant>(IntegerLiteral<Lexeme=3>)")]
    [Arguments("$x instance of jnode(-3)", "JNodeType<KeySelector=Constant>(IntegerLiteral<Lexeme=-3>")]
    [Arguments("$x instance of jnode(1.5)", "JNodeType<KeySelector=Constant>(DecimalLiteral")]
    [Arguments("$x instance of jnode(true())", "JNodeType<KeySelector=Constant>(FunctionCall")]
    [Arguments("$x instance of jnode(false(), item())", "JNodeType<KeySelector=Constant>(FunctionCall")]
    [Arguments("$x instance of jnode(#a)", "JNodeType<KeySelector=Constant>(QNameLiteral")]
    [Arguments("$x instance of jnode(# a)", "JNodeType<KeySelector=Constant>(QNameLiteral")]
    [Arguments("$x instance of jnode(#p:a, xs:string)", "JNodeType<KeySelector=Constant>(QNameLiteral")]
    [Arguments("$x instance of jnode(#Q{urn:x}a)", "JNodeType<KeySelector=Constant>(QNameLiteral")]
    [Arguments(
        "$x instance of jnode(k, xs:string)",
        "JNodeType<KeySelector=Constant>(StringLiteral<Value=k> SequenceType"
    )]
    [Arguments("$x instance of jnode(*, map(*))", "JNodeType<KeySelector=Any>(SequenceType")]
    [Arguments("$x instance of jnode((), array(*)*)", "JNodeType<KeySelector=Root>(SequenceType")]
    [Arguments("$x instance of jnode()*", "SequenceType<Occurrence=ZeroOrMore>(JNodeType")]
    [Arguments("$x instance of jnode(k)?", "SequenceType<Occurrence=ZeroOrOne>(JNodeType")]
    [Arguments("$x treat as jnode(*, item()*)+", "TreatExpression")]
    [Arguments("$x instance of (jnode(k) | xs:integer)", "ChoiceItemType(JNodeType")]
    [Arguments("$x instance of array(jnode())", "TypedArrayTest")]
    [Arguments("$x instance of jnode(*, jnode())", "JNodeType<KeySelector=Any>(SequenceType")]
    public async Task Parse_JNodeType_InVersion40_YieldsTheJNodeType(string text, string fragment)
    {
        var tree = Tree(text, XPathVersion.V40);

        await Assert.That(tree).Contains(fragment);
    }

    [Test]
    [Arguments("$x instance of xnode()", "AnyXNodeTest")]
    [Arguments("$x instance of node()", "AnyKindTest")]
    [Arguments("child::xnode()", "AnyXNodeTest")]
    [Arguments("child::node()", "AnyKindTest")]
    public async Task Parse_XNodeAndNode_AreDistinctTests(string text, string fragment) =>
        await Assert.That(Tree(text, XPathVersion.V40)).Contains(fragment);

    [Test]
    [Arguments("$x instance of jnode()")]
    [Arguments("$x instance of jnode(*)")]
    [Arguments("$x instance of jnode(k, xs:string)")]
    public async Task Parse_JNodeType_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    public async Task Parse_JNodeCall_InVersion31_IsAnOrdinaryFunctionCall() =>
        await Assert.That(Tree("jnode()", XPathVersion.V31)).Contains("FunctionCall");

    // Under V40 jnode(...) is the node test of a step (slice 3 of #3011), never a function call.
    [Test]
    [Arguments("jnode()")]
    [Arguments("child::jnode('a')")]
    [Arguments("a/jnode(*, xs:integer)")]
    public async Task Parse_JNodeCall_InVersion40_IsANodeTest(string expression) =>
        await Assert.That(Tree(expression, XPathVersion.V40)).Contains("JNodeKindTest");

    [Test]
    [Arguments("$x instance of jnode(k,)")]
    [Arguments("$x instance of jnode(,)")]
    [Arguments("$x instance of jnode(*,)")]
    [Arguments("$x instance of jnode(1 + 2)")]
    [Arguments("$x instance of jnode(*, *)")]
    [Arguments("$x instance of jnode(() , )")]
    [Arguments("$x instance of jnode((1))")]
    [Arguments("$x instance of jnode(k")]
    [Arguments("$x instance of jnode(p:k)")]
    [Arguments("$x instance of jnode(true(1))")]
    [Arguments("$x instance of jnode(not(true()))")]
    public async Task Parse_MalformedJNodeType_FailsWithXPST0003(string text) =>
        await Assert.That(Diagnose(text, XPathVersion.V40).QName).IsEqualTo(XPathErrorCodes.XPST0003);

    [Test]
    [Arguments("$x instance of jnode(true())")]
    [Arguments("$x instance of jnode(#a)")]
    public async Task Parse_BooleanAndQNameConstants_InVersion31_FailWithXPST0003(string text) =>
        await Assert.That(Diagnose(text, XPathVersion.V31).QName).IsEqualTo(XPathErrorCodes.XPST0003);
}
