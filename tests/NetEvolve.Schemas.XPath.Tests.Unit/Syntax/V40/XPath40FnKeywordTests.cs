namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The XPath 4.0 keyword <c>fn</c>, a synonym of <c>function</c> in <c>fn($x, $y) { E }</c>.</summary>
public class XPath40FnKeywordTests
{
    [Test]
    [Arguments("fn($x) { $x }", "function($x) { $x }")]
    [Arguments("fn() { 1 }", "function() { 1 }")]
    [Arguments(
        "fn ($x as xs:integer, $y) as xs:integer { $x + $y }",
        "function($x as xs:integer, $y) as xs:integer { $x + $y }"
    )]
    public async Task Parse_FnKeyword_EqualsTheFunctionKeyword(string fn, string function) =>
        await Assert.That(Tree(fn, XPathVersion.V40)).IsEqualTo(Tree(function, XPathVersion.V40));

    [Test]
    [Arguments("fn($x) { $x }")]
    [Arguments("fn() { 1 }")]
    public async Task Parse_FnKeyword_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("(fn($x, $y) { $x + $y })(1, 2)", "integer:3")]
    [Arguments("(fn() { 7 })()", "integer:7")]
    [Arguments("let $f := fn($a) as xs:integer { $a * 2 } return $f(4)", "integer:8")]
    public async Task Evaluate_FnKeyword_CreatesAnInlineFunction(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);
}
