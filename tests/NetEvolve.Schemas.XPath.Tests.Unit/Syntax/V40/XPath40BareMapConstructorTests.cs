namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The bare map constructor <c>{ k : v }</c> and the shorthand entry <c>{ $a }</c> of XPath 4.0.</summary>
public class XPath40BareMapConstructorTests
{
    private const string EntryA = "MapEntry(StringLiteral<Value=a> VariableReference(a))";

    [Test]
    [Arguments("{ }", "MapConstructor")]
    [Arguments("{}", "MapConstructor")]
    [Arguments("{ 'a' : 1 }", "MapConstructor(MapEntry(StringLiteral<Value=a> IntegerLiteral<Lexeme=1>))")]
    [Arguments("{ $a }", "MapConstructor(" + EntryA + ")")]
    [Arguments("map { $a }", "MapConstructor(" + EntryA + ")")]
    public async Task Parse_MapConstructor_InVersion40(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("{ 'a' : 1 }")]
    [Arguments("{ }")]
    [Arguments("{ $a }")]
    [Arguments("map { $a }")]
    public async Task Parse_BareBracesAndShorthand_InVersion31_FailWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    // A single expression without a colon delivers the maps to merge (XQuery 4.0 draft, MapConstructorEntry): it parses, and a value that is
    // no map is a type error when the constructor runs.
    [Test]
    [Arguments("{ 1 }", "MapConstructor(MapEntry(IntegerLiteral<Lexeme=1>))")]
    [Arguments("{ 'a' }", "MapConstructor(MapEntry(StringLiteral<Value=a>))")]
    public async Task Parse_EntryOfANonVariable_IsAnEntryThatMergesMaps(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("{ 1 }", "MapConstructor(MapEntry(IntegerLiteral<Lexeme=1>))")]
    [Arguments("{ 'a' }", "MapConstructor(MapEntry(StringLiteral<Value=a>))")]
    [Arguments(
        "{ $a + 1 }",
        "MapConstructor(MapEntry(ArithmeticExpression<Operator=Add>(VariableReference(a) IntegerLiteral<Lexeme=1>)))"
    )]
    public async Task Parse_AnEntryThatIsNotAVariable_IsAnEntryWithoutAValue_InVersion40(
        string text,
        string expected
    ) => await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("{ 1 }")]
    [Arguments("{ 'a' }")]
    [Arguments("map { (1, 2) }")]
    public async Task Run_EntryThatIsNoMap_RaisesXPTY0004(string text) =>
        await Assert.That(MapFixture.Code(text, XPathVersion.V40)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("map:size({ { 'a': 1 }, { 'b': 2 } })", "integer:2")]
    [Arguments("map:size(map { map { 'a': 1 } })", "integer:1")]
    [Arguments("map:size({ (), { 'a': 1 }, () })", "integer:1")]
    [Arguments("map:size({ 'a': 1, { 'b': 2 } })", "integer:2")]
    public async Task Run_EntryThatIsAMap_MergesItsEntries(string text, string expected) =>
        await Assert.That(MapFixture.Run(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    public async Task Run_EntryThatRepeatsAKey_RaisesXQDY0137() =>
        await Assert.That(MapFixture.Code("{ { 'a': 1 }, { 'a': 2 } }", XPathVersion.V40)).IsEqualTo("XQDY0137");

    [Test]
    public async Task Parse_FocusFunctionBody_IsNotAMapConstructor() =>
        await Assert.That(Tree("fn { 1 }", XPathVersion.V40)).DoesNotContain("MapConstructor");

    [Test]
    public async Task Parse_BareMapInsideAFocusFunctionBody_IsAMap() =>
        await Assert.That(Tree("fn { { 'a' : . } }", XPathVersion.V40)).Contains("MapConstructor(MapEntry(");

    [Test]
    public async Task Parse_BareMapInsideAnEnclosedExpression_IsAMap() =>
        await Assert.That(Tree("function() { { 'a' : 1 } }", XPathVersion.V40)).Contains("MapConstructor(MapEntry(");

    [Test]
    [Arguments("map:size({ 'a' : 1, 'b' : 2 })", "integer:2")]
    [Arguments("map:size({ })", "integer:0")]
    [Arguments("{ 'a' : 1, 'b' : 2 }?b", "integer:2")]
    [Arguments("let $a := 5 return { $a }?a", "integer:5")]
    [Arguments("let $a := 5, $b := 'x' return map:size({ $a, $b })", "integer:2")]
    [Arguments("let $a := 5 return { $a, 'b' : 6 }?b", "integer:6")]
    [Arguments("fn { { 'a' : . } }(7)?a", "integer:7")]
    [Arguments("function() { { 'a' : 1 } }()?a", "integer:1")]
    public async Task Evaluate_MapConstructor_InVersion40(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
        .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
        .Build();

    private static string Run(string expression)
    {
        _ = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out _);
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                Statics,
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out var compiled,
                out var diagnostic
            )
        )
        {
            throw new InvalidOperationException(diagnostic.QName.LocalName);
        }

        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(compiled!.Evaluate(context));
    }
}
