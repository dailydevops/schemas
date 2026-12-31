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

    private const string Date = "parts-of-dateTime(xs:date('2026-09-13'))";

    [Test]
    [Arguments("(" + Date + " but with map { 'year': 2030, 'month': 10 })?year", "integer:2030")]
    [Arguments("(" + Date + " but with map { 'year': 2030, 'month': 10 })?day", "integer:13")]
    [Arguments("(" + Date + " but with map { 'month': 10 })?month", "integer:10")]
    [Arguments("Q{http://www.w3.org/2005/xpath-functions/map}size(" + Date + " but with map { })", "integer:7")]
    [Arguments("(" + Date + " but with map { 'year': 2030 } but with map { 'year': 2031 })?year", "integer:2031")]
    [Arguments("(" + Date + " but with map { 'year': 2030 }) instance of map(*)", "boolean:True")]
    [Arguments(
        "let $m := " + Date + " return (($m but with map { 'year': 2030 })?year, $m?year)",
        "integer:2030, integer:2026"
    )]
    [Arguments(
        "(" + Date + " but with { 'timezone': xs:duration('PT1H') })?timezone instance of xs:dayTimeDuration",
        "boolean:True"
    )]
    public async Task Evaluate_ButWith_MergesTheRightMapOverTheRecord(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("(" + Date + " but with [map { 'year': 2027 }]/1)?year", "integer:2027")]
    [Arguments("(" + Date + " but with [map { 'year': 2027 }]/1) => build-dateTime() => string()", "string:2027-09-13")]
    [Arguments(
        "(" + Date + " but with { 'year': 2027, 'month': 10 }) => build-dateTime() => string()",
        "string:2027-10-13"
    )]
    public async Task Evaluate_ButWith_CoercesAJNodeToItsValue(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("map { 'a': 2, 'b': 3 } but with map { 'a': 1 }")]
    [Arguments("{'a': 2, 'b': 3} but with {'a': 1}")]
    [Arguments("map { 'a': 1 } but with map { 'c': 5 }")]
    [Arguments("map { } but with map { }")]
    public async Task Evaluate_ButWith_WithAPlainMapOnTheLeft_RaisesXPTY0004(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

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
