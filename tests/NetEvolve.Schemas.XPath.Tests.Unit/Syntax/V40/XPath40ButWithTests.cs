namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The <c>but with</c> operator of XPath 4.0: the entries of the right map replace those of the left map.</summary>
public class XPath40ButWithTests
{
    private const string AB = "VariableReference(a) VariableReference(b)";

    [Test]
    [Arguments("$a but with $b", "ButWithExpression(" + AB + ")")]
    [Arguments("$a but with $b but with $c", "ButWithExpression(ButWithExpression(" + AB + ") VariableReference(c))")]
    [Arguments(
        "$a intersect $b but with $c",
        "SetExpression<Operator=Intersect>(VariableReference(a) ButWithExpression(VariableReference(b) VariableReference(c)))"
    )]
    [Arguments(
        "$a but with $b except $c",
        "SetExpression<Operator=Except>(ButWithExpression(" + AB + ") VariableReference(c))"
    )]
    [Arguments(
        "$a union $b but with $c",
        "SetExpression<Operator=Union>(VariableReference(a) ButWithExpression(VariableReference(b) VariableReference(c)))"
    )]
    public async Task Parse_ButWith_FollowsTheGrammarPrecedence(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("$a but with $b instance of xs:integer")]
    [Arguments("$a instance of xs:integer but with $b")]
    public async Task Parse_ButWith_TakesInstanceOfExpressionsAsOperands(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).Contains("InstanceOfExpression(");

    [Test]
    [Arguments("$a but with $b")]
    [Arguments("map { 'a': 1 } but with map { 'a': 2 }")]
    public async Task Parse_ButWith_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("$a but")]
    [Arguments("$a but $b")]
    [Arguments("$a but with")]
    public async Task Parse_IncompleteButWith_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("but")]
    [Arguments("with")]
    [Arguments("/but/with")]
    public async Task Parse_ButAndWithAsNames_AreStillNameTestsInVersion40(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(Tree(text, XPathVersion.V31));

    [Test]
    [Arguments("(map { 'a': 1, 'b': 2 } but with map { 'a': 3 })?a", "integer:3")]
    [Arguments("(map { 'a': 1, 'b': 2 } but with map { 'a': 3 })?b", "integer:2")]
    [Arguments("(map { 'a': 1 } but with map { 'c': 5 })?c", "integer:5")]
    [Arguments("count((map { 'a': 1 } but with map { 'b': 2 })?*)", "integer:2")]
    [Arguments("count((map { 'a': 1 } but with map { })?*)", "integer:1")]
    [Arguments("(map { 'a': 1 } but with map { 'a': () })?a", "()")]
    [Arguments("(map { 'a': 1 } but with map { 'a': 2 } but with map { 'a': 3 })?a", "integer:3")]
    [Arguments("(map { 'a': 1 } but with map { 'a': 2 }) instance of map(*)", "boolean:True")]
    [Arguments("let $m := map { 'a': 1 } return (($m but with map { 'a': 2 })?a, $m?a)", "integer:2, integer:1")]
    public async Task Evaluate_ButWith_MergesTheRightMapOverTheLeftMap(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("[1, 2] but with map { 'a': 1 }")]
    [Arguments("map { 'a': 1 } but with [1, 2]")]
    [Arguments("[1] but with [2]")]
    [Arguments("() but with map { 'a': 1 }")]
    [Arguments("map { 'a': 1 } but with ()")]
    [Arguments("1 but with map { 'a': 1 }")]
    [Arguments("(map { 'a': 1 }, map { 'b': 1 }) but with map { 'a': 2 }")]
    public async Task Evaluate_ButWith_WithAnOperandThatIsNoSingleMap_RaisesXPTY0004(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");
}
