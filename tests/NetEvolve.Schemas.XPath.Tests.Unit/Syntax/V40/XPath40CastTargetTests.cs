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
    [Arguments("'1' cast as (xs:integer | xs:string)", "integer:1")]
    [Arguments("xs:untypedAtomic('1') cast as (xs:integer | xs:string)", "integer:1")]
    [Arguments("xs:anyURI('1') cast as (xs:integer | xs:string)", "string:1")]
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
    [Arguments("map{'a': 'x'} cast as record(a as xs:integer)", "FORG0001")]
    [Arguments("(map{}, map{}) cast as map(*)", "XPTY0004")]
    [Arguments("1 cast as (xs:integer | xs:foo)", "XPST0051")]
    [Arguments("1 cast as (xs:integer | node())", "XPST0080")]
    [Arguments("1 cast as (xs:anyAtomicType | xs:string)", "XPST0080")]
    public async Task Evaluate_CastThatFails_RaisesTheErrorOfTheCast(string expression, string code) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo(code);

    [Test]
    [Arguments("xs:QName('a') cast as (xs:QName | xs:string)", "kind:QName")]
    [Arguments("1 cast as (xs:date | (xs:string | xs:integer))", "integer:1")]
    [Arguments("1 cast as (xs:date | enum('1'))", "string:1")]
    [Arguments("'z' cast as (enum('a') | enum('z'))", "string:z")]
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

    [Test]
    [Arguments("string-join([1, 2] cast as array(xs:string), ',')", "string:1,2")]
    [Arguments("([(1, 2), 3] cast as array(xs:string+))(1)[2]", "string:2")]
    [Arguments("([['1'], '2'] cast as array(xs:integer))(1) instance of xs:integer", "boolean:True")]
    [Arguments("([1, '2'] cast as array(xs:numeric))(2) instance of xs:double", "boolean:True")]
    [Arguments("([['a']] cast as array(array(xs:QName)))(1)(1) instance of xs:QName", "boolean:True")]
    [Arguments("([1, 'x'] cast as array((xs:integer | xs:string)))(2)", "string:x")]
    [Arguments("({'10': 1} cast as map(xs:integer, xs:string))(10)", "string:1")]
    [Arguments("({'x': ['1']} cast as map(xs:string, array(xs:integer)))?x(1) instance of xs:integer", "boolean:True")]
    [Arguments(
        "({'y': '2', 'z': 3} cast as record(x as xs:integer?, y as xs:integer))?y instance of xs:integer",
        "boolean:True"
    )]
    [Arguments("count(({'a': 1, 'z': 3} cast as record(a as xs:integer))?*)", "integer:1")]
    [Arguments(
        "(random-number-generator() cast as record(number as xs:double)) instance of fn:random-number-generator-record",
        "boolean:False"
    )]
    public async Task Evaluate_Cast_ToAnArrayMapOrRecordType_CastsMemberByMember(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("{12: 'a', '12': 'b'} cast as map(xs:string, xs:string)", "XQDY0137")]
    [Arguments("['x'] cast as array(xs:integer)", "FORG0001")]
    [Arguments("[1] cast as array(function(*))", "XPTY0004")]
    [Arguments("[1] cast as array(empty-sequence())", "XPTY0004")]
    [Arguments("[()] cast as array(xs:integer)", "XPTY0004")]
    [Arguments("{'a': 1} cast as record(a as xs:integer, b as xs:integer)", "XPTY0004")]
    [Arguments("1 cast as (xs:integer | map(*))", "XPST0080")]
    [Arguments("1 castable as (xs:integer | array(*))", "XPST0080")]
    public async Task Evaluate_Cast_ToAnArrayMapOrRecordType_RaisesTheError(string expression, string code) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo(code);

    [Test]
    [Arguments("['x'] castable as array(xs:integer)")]
    [Arguments("{12: 'a', '12': 'b'} castable as map(xs:string, xs:string)")]
    [Arguments("map{} castable as xs:integer")]
    [Arguments("[[], (), [[3, map{}]]] castable as xs:integer")]
    public async Task Evaluate_Castable_WhereTheCastFails_IsFalse(string expression) =>
        await Assert.That(Run(expression)).IsEqualTo("boolean:False");

    [Test]
    public async Task Evaluate_Castable_AMapInVersion31_StillRaisesFOTY0013() =>
        await Assert
            .That(FunctionItemFixture.Code("map{} castable as xs:integer", version: XPathVersion.V31))
            .IsEqualTo("FOTY0013");

    private static string Run(string expression) => FunctionItemFixture.Run(expression, version: XPathVersion.V40);
}
