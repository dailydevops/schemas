namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>XPath 4.0 keyword arguments: <c>f(a, name := v)</c> on inline functions and a small set of built-in functions.</summary>
public class XPath40KeywordArgumentTests
{
    [Test]
    [Arguments("f(1, b := 2)", "FunctionCall(")]
    [Arguments("$f(1, b := 2)", "DynamicFunctionCall(")]
    public async Task Parse_KeywordArgument_InVersion40_IsACall(string text, string prefix) =>
        await Assert.That(Tree(text, XPathVersion.V40)).StartsWith(prefix);

    [Test]
    [Arguments("f(1, b := 2)")]
    [Arguments("$f(b := 2)")]
    public async Task Parse_KeywordArgument_InVersion31_FailsWithXPST0003(string text) =>
        await Assert.That(Diagnose(text, XPathVersion.V31).QName).IsEqualTo(XPathErrorCodes.XPST0003);

    [Test]
    [Arguments("f(a := 1, 2)")]
    [Arguments("f(a := 1, a := 2)")]
    public async Task Parse_KeywordArgument_PositionalAfterKeywordOrDuplicate_FailsWithXPST0003(string text) =>
        await Assert.That(Diagnose(text, XPathVersion.V40).QName).IsEqualTo(XPathErrorCodes.XPST0003);

    [Test]
    [Arguments("(function($a, $b) { $a - $b })(10, b := 3)", "integer:7")]
    [Arguments("(function($a, $b) { $a - $b })(b := 3, a := 10)", "integer:7")]
    [Arguments("let $f := function($a, $b) { $a - $b } return $f(a := 10, b := 4)", "integer:6")]
    [Arguments("contains('abc', substring := 'b')", "boolean:True")]
    [Arguments("contains(substring := 'z', value := 'abc')", "boolean:False")]
    [Arguments("starts-with(value := 'abc', substring := 'a')", "boolean:True")]
    [Arguments("'abc' => ends-with(substring := 'c')", "boolean:True")]
    public async Task Evaluate_KeywordArgument_BindsByName(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("string-length(val := 'x')")]
    [Arguments("xs:string(value := 'x')")]
    [Arguments("contains('abc', foo := 'b')")]
    [Arguments("contains(substring := 'b')")]
    [Arguments("contains('abc', value := 'b')")]
    public async Task Evaluate_KeywordArgument_OnUnknownNames_OrNonBuiltIns_RaisesXPST0017(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPST0017");

    [Test]
    [Arguments("(function($a) { $a })(z := 1)")]
    [Arguments("(function($a, $b) { $a })(b := 1)")]
    [Arguments("[1, 2](a := 1)")]
    public async Task Evaluate_KeywordArgument_DynamicMismatch_RaisesXPTY0004(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("substring(value := ?, start := 3)('hello')", "string:llo")]
    [Arguments("substring(?, start := 3)('hello')", "string:llo")]
    [Arguments("substring('hello', start := ?)(4)", "string:lo")]
    [Arguments("substring(start := ?, value := ?)('hello', 2)", "string:ello")]
    [Arguments("substring(start := ?, value := ?, length := ?)('hello', 2, 3)", "string:ell")]
    [Arguments("contains(substring := ?, value := ?)('abc', 'b')", "boolean:True")]
    [Arguments("contains(substring := ?, value := 'abc')('c')", "boolean:True")]
    [Arguments("abs(value := ?)(-4)", "integer:4")]
    [Arguments("function-arity(substring(start := ?, value := ?))", "integer:2")]
    public async Task Evaluate_KeywordPlaceholder_BuildsAPartialFunctionInParameterOrder(
        string expression,
        string expected
    ) => await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("substring(value := ?, start := 1)")]
    [Arguments("abs(value := ?)")]
    public async Task Parse_KeywordPlaceholder_InVersion40_IsACall(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).StartsWith("FunctionCall(");

    [Test]
    [Arguments("substring(value := ?, start := 1)")]
    [Arguments("abs(value := ?)")]
    public async Task Parse_KeywordPlaceholder_InVersion31_FailsWithXPST0003(string text) =>
        await Assert.That(Diagnose(text, XPathVersion.V31).QName).IsEqualTo(XPathErrorCodes.XPST0003);

    [Test]
    [Arguments("abs(value := ? + 1)")]
    [Arguments("abs(value := ?, value := ?)")]
    public async Task Parse_KeywordPlaceholder_OtherShapes_FailWithXPST0003(string text) =>
        await Assert.That(Diagnose(text, XPathVersion.V40).QName).IsEqualTo(XPathErrorCodes.XPST0003);

    [Test]
    [Arguments("abs(foo := ?)", "XPST0017")]
    [Arguments("let $f := function($a) { $a } return $f(b := ?)", "XPST0003")]
    public async Task Evaluate_KeywordPlaceholder_UnknownNameOrDynamicCall_RaisesTheError(
        string expression,
        string code
    ) => await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo(code);

    [Test]
    [Arguments("local:contains('a', substring := 'a')", "XPST0017")]
    [Arguments("nosuch:contains('a', substring := 'a')", "XPST0081")]
    [Arguments("let $f := function($a) { $a } return $f(?, b := 1)", "XPST0003")]
    public async Task Evaluate_KeywordArgument_OtherNamespaceUnknownPrefixOrPlaceholder_RaisesTheError(
        string expression,
        string code
    ) => await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo(code);

    [Test]
    public async Task Evaluate_KeywordArgument_SkippedMiddleParameter_RaisesXPTY0004() =>
        await Assert
            .That(FunctionItemFixture.Code("(function($a, $b, $c) { $a })(1, c := 3)", version: XPathVersion.V40))
            .IsEqualTo("XPTY0004");

    [Test]
    [Arguments("contains('a', substring := 'a')")]
    [Arguments("'a' => contains(substring := 'a')")]
    [Arguments("let $f := function($a) { $a } return $f(a := 1)")]
    public async Task Infer_KeywordArgument_IsPessimistic(string expression)
    {
        var statics = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V40).WithStaticTyping().Build();
        _ = XPathParser.TryParse(expression, XPathVersion.V40, 100, out var syntax, out _);
        var type = new StaticTypeInferrer(StaticTypeEnvironment.Create(statics)).Infer(syntax!).ToString();
        await Assert.That(type).IsEqualTo("item()*");
    }
}
