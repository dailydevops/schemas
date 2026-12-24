namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>Choice, enumeration, record, map, and array types as the targets of <c>cast as</c> and <c>castable as</c> under XPath 4.0.</summary>
public class XPath40CastTargetTests
{
    [Test]
    [Arguments(
        "$a cast as (xs:integer | xs:string)",
        "TypedCastExpression<AllowsEmpty=False>(VariableReference(a) ChoiceItemType(AtomicType(xs:integer) AtomicType(xs:string)))"
    )]
    [Arguments(
        "$a cast as (xs:integer | xs:string)?",
        "TypedCastExpression<AllowsEmpty=True>(VariableReference(a) ChoiceItemType(AtomicType(xs:integer) AtomicType(xs:string)))"
    )]
    [Arguments(
        "$a cast as enum('a', 'b')",
        "TypedCastExpression<AllowsEmpty=False>(VariableReference(a) EnumerationType)"
    )]
    [Arguments("$a cast as map(*)", "TypedCastExpression<AllowsEmpty=False>(VariableReference(a) AnyMapTest)")]
    [Arguments("$a cast as array(*)?", "TypedCastExpression<AllowsEmpty=True>(VariableReference(a) AnyArrayTest)")]
    [Arguments(
        "$a cast as record(x as xs:integer)",
        "TypedCastExpression<AllowsEmpty=False>(VariableReference(a) TypedRecordTest(RecordFieldDeclaration<Name=x>(SequenceType<Occurrence=ExactlyOne>(AtomicType(xs:integer)))))"
    )]
    [Arguments(
        "$a castable as enum('a')",
        "TypedCastableExpression<AllowsEmpty=False>(VariableReference(a) EnumerationType)"
    )]
    [Arguments(
        "$a castable as (xs:integer | xs:string)?",
        "TypedCastableExpression<AllowsEmpty=True>(VariableReference(a) ChoiceItemType(AtomicType(xs:integer) AtomicType(xs:string)))"
    )]
    public async Task Parse_TheTargetForms_BuildTheTypedCastNodes(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments(
        "$a cast as xs:integer",
        "CastExpression(VariableReference(a) SingleType<AllowsEmpty=False>(xs:integer))"
    )]
    [Arguments(
        "$a castable as xs:integer?",
        "CastableExpression(VariableReference(a) SingleType<AllowsEmpty=True>(xs:integer))"
    )]
    public async Task Parse_ANamedTarget_KeepsTheSingleTypeNode(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("$a cast as (xs:integer | xs:string)")]
    [Arguments("$a cast as enum('a')")]
    [Arguments("$a cast as map(*)")]
    [Arguments("$a cast as array(*)")]
    [Arguments("$a cast as record(*)")]
    [Arguments("$a castable as (xs:integer | xs:string)")]
    [Arguments("$a castable as enum('a')")]
    [Arguments("$a castable as map(*)")]
    [Arguments("$a castable as array(*)")]
    public async Task Parse_TheTargetForms_InVersion31_FailWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("$a cast as (xs:integer)")]
    [Arguments("$a cast as item()")]
    [Arguments("$a cast as xs:integer*")]
    public async Task Parse_AnInvalidTarget_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("1 cast as (xs:integer | xs:string)", "integer:1")]
    [Arguments("'1' cast as (xs:integer | xs:string)", "string:1")]
    [Arguments("'12' cast as (xs:date | xs:integer)", "integer:12")]
    [Arguments("'x' cast as (xs:integer | xs:string)", "string:x")]
    [Arguments("() cast as (xs:integer | xs:string)?", "()")]
    [Arguments("'a' cast as enum('a')", "string:a")]
    [Arguments("xs:untypedAtomic('b') cast as enum('a', 'b')", "string:b")]
    [Arguments("(map{} cast as map(*)) instance of map(*)", "boolean:True")]
    [Arguments("([] cast as array(*)) instance of array(*)", "boolean:True")]
    [Arguments("(map{'a': 1} cast as record(a as xs:integer))?a", "integer:1")]
    [Arguments("(map{'a': 1} cast as map(xs:string, xs:double))?a instance of xs:double", "boolean:True")]
    [Arguments("([1, 2] cast as array(xs:double))(2) instance of xs:double", "boolean:True")]
    [Arguments("() cast as map(*)?", "()")]
    [Arguments("(map{} cast as (map(*) | xs:string)) instance of map(*)", "boolean:True")]
    public async Task Evaluate_Cast_ToTheTargetForms_ReturnsTheConvertedValue(string expression, string expected)
    {
        var actual = Run(expression);

        await Assert.That(actual.StartsWith(expected, System.StringComparison.Ordinal)).IsTrue();
    }

    [Test]
    [Arguments("1 castable as (xs:integer | xs:string)", "boolean:True")]
    [Arguments("'a' castable as (xs:integer | xs:date)", "boolean:False")]
    [Arguments("'a' castable as enum('a')", "boolean:True")]
    [Arguments("'b' castable as enum('a')", "boolean:False")]
    [Arguments("() castable as enum('a')", "boolean:False")]
    [Arguments("() castable as enum('a')?", "boolean:True")]
    [Arguments("(1, 2) castable as enum('1')", "boolean:False")]
    [Arguments("map{} castable as map(*)", "boolean:True")]
    [Arguments("[] castable as array(*)", "boolean:True")]
    [Arguments("1 castable as map(*)", "boolean:False")]
    [Arguments("map{} castable as array(*)", "boolean:False")]
    [Arguments("map{'a': 1} castable as record(a as xs:integer)", "boolean:True")]
    [Arguments("map{'a': 'x'} castable as record(a as xs:integer)", "boolean:False")]
    [Arguments("[1, 'x'] castable as array(xs:double)", "boolean:False")]
    [Arguments("() castable as map(*)", "boolean:False")]
    [Arguments("() castable as map(*)?", "boolean:True")]
    public async Task Evaluate_Castable_ToTheTargetForms_ReportsWhetherTheCastSucceeds(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("'b' cast as enum('a')", "FORG0001")]
    [Arguments("'a' cast as (xs:integer | xs:date)", "FORG0001")]
    [Arguments("(1, 2) cast as (xs:integer | xs:string)", "XPTY0004")]
    [Arguments("() cast as (xs:integer | xs:string)", "XPTY0004")]
    [Arguments("() cast as map(*)", "XPTY0004")]
    [Arguments("1 cast as map(*)", "XPTY0004")]
    [Arguments("[] cast as map(*)", "XPTY0004")]
    [Arguments("map{'a': 'x'} cast as record(a as xs:integer)", "XPTY0004")]
    [Arguments("(map{}, map{}) cast as map(*)", "XPTY0004")]
    [Arguments("1 cast as (xs:integer | xs:foo)", "XPST0051")]
    [Arguments("1 cast as (xs:integer | node())", "XPST0051")]
    [Arguments("1 cast as (xs:anyAtomicType | xs:string)", "XPST0080")]
    public async Task Evaluate_CastThatFails_RaisesTheErrorOfTheCast(string expression, string code) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo(code);

    [Test]
    [Arguments("xs:QName('a') cast as (xs:QName | xs:string)", "kind:QName")]
    [Arguments("1 cast as (xs:date | (xs:string | xs:integer))", "integer:1")]
    [Arguments("1 cast as (xs:date | enum('1'))", "string:1")]
    [Arguments("'z' cast as (enum('a') | enum('z'))", "string:z")]
    [Arguments("(map{'a': 'x'} cast as (record(a as xs:integer) | map(*)))?a", "string:x")]
    public async Task Evaluate_Cast_ThroughNestedAndMixedAlternatives_TakesTheFirstThatSucceeds(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).StartsWith(expected);

    [Test]
    [Arguments("(1, 2) castable as (xs:integer | xs:string)", "boolean:False")]
    [Arguments("[1, 2] castable as (xs:integer | xs:string)", "boolean:False")]
    [Arguments("map{} castable as enum('a')", "boolean:False")]
    [Arguments("xs:QName('a') castable as enum('a')", "boolean:True")]
    [Arguments("() castable as (xs:integer | xs:string)?", "boolean:True")]
    public async Task Evaluate_Castable_ForAtomizingAlternatives_ReportsTheOutcome(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    private static string Run(string expression) => FunctionItemFixture.Run(expression, version: XPathVersion.V40);
}
