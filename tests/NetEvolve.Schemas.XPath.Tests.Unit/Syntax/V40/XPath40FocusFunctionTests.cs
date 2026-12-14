namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The focus function of XPath 4.0: <c>fn { E }</c> and <c>function { E }</c> bind the argument to the context value.</summary>
public class XPath40FocusFunctionTests
{
    [Test]
    [Arguments("fn { . }")]
    [Arguments("function { . }")]
    [Arguments("fn { }")]
    [Arguments("function { 1, 2 }")]
    public async Task Parse_FocusFunction_IsAnInlineFunction(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).StartsWith("InlineFunctionExpression(");

    [Test]
    [Arguments("fn { . }")]
    [Arguments("function { . }")]
    public async Task Parse_FocusFunction_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    public async Task Parse_FnWithoutBrace_IsStillANameTestInVersion40() =>
        await Assert.That(Tree("fn", XPathVersion.V40)).IsEqualTo(Tree("fn", XPathVersion.V31));

    [Test]
    [Arguments("(fn { . + 1 })(2)", "integer:3")]
    [Arguments("(function { . * 2 })(4)", "integer:8")]
    [Arguments("(fn { })(1)", "()")]
    [Arguments("(fn { ., . })(1)", "integer:1, integer:1")]
    [Arguments("(fn { position() = 1 and last() = 1 })('a')", "boolean:True")]
    [Arguments("(fn { string-length(.) })('abc')", "integer:3")]
    [Arguments("let $x := 10 return (fn { . + $x })(5)", "integer:15")]
    [Arguments("(fn { . + 1 })(1) ! (fn { . * 3 })(.)", "integer:6")]
    [Arguments("fn { . }", "kind:Function")]
    public async Task Evaluate_FocusFunction_BindsTheArgumentAsTheContext(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("(fn { . })((1, 2))", "integer:1, integer:2")]
    [Arguments("(fn { count(.) })((1, 2, 3))", "integer:3")]
    [Arguments("(fn { count(.) })(())", "integer:0")]
    [Arguments("(fn { sum(.) })((1, 2, 3))", "integer:6")]
    [Arguments("(fn { position() = 1 and last() = 1 })((5, 6))", "boolean:True")]
    [Arguments("(fn { position() = 1 and last() = 1 })(())", "boolean:True")]
    [Arguments("(fn { for $i in . return $i * 2 })((1, 2))", "integer:2, integer:4")]
    public async Task Evaluate_FocusFunction_WithASequenceArgument_BindsTheWholeSequenceAsTheContextValue(
        string expression,
        string expected
    ) => await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("(fn { . + 1 })((1, 2))")]
    [Arguments("(fn { string-length() })((1, 2))")]
    public async Task Evaluate_FocusFunction_WithASequenceArgument_ForASingleItemOperation_RaisesXPTY0004(
        string expression
    ) => await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");
}
