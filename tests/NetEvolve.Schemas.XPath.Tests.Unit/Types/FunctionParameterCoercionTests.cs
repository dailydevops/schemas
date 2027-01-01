namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

/// <summary>The coercion rules of XPath 4.0 applied to the parameters and results of inline functions, to <c>coerce as</c>, and to the members of maps, arrays, and records (issue 3468).</summary>
public class FunctionParameterCoercionTests
{
    [Test]
    [Arguments("function($x as xs:decimal) { $x instance of xs:decimal }(3.14159e0)", "boolean:True")]
    [Arguments("function($x as xs:decimal) { $x instance of xs:decimal }(xs:float(1.5e0))", "boolean:True")]
    [Arguments("fn($x as xs:decimal) { $x instance of xs:decimal }(1e0)", "boolean:True")]
    [Arguments("fn($x as xs:double) { $x instance of xs:double }(1.5)", "boolean:True")]
    [Arguments("fn($x as (xs:decimal | xs:float)) { $x instance of xs:float }(xs:double('-INF'))", "boolean:True")]
    [Arguments(
        "fn($x as xs:float*) { every $i in $x satisfies $i instance of xs:float }((1, 2e0, 0.5))",
        "boolean:True"
    )]
    [Arguments("(13e0 coerce as xs:decimal) instance of xs:decimal", "boolean:True")]
    public async Task Evaluate_InlineFunctionWithANumericParameter_ConvertsTheArgument(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments(
        "fn($in as xs:base64Binary*) { string-join($in ! lower-case(string(.)), ';') }((xs:base64Binary('ABCD'), xs:hexBinary('01020304')))",
        "string:abcd;aqidba=="
    )]
    [Arguments(
        "fn($in as xs:hexBinary*) { string-join($in ! lower-case(string(.)), ';') }((xs:base64Binary('ABCD'), xs:hexBinary('01020304')))",
        "string:001083;01020304"
    )]
    [Arguments(
        "fn($in as record(x as xs:base64Binary*)) { string-join($in?x ! lower-case(string(.)), ';') }(map { 'x': (xs:base64Binary('ABCD'), xs:hexBinary('01020304')) })",
        "string:abcd;aqidba=="
    )]
    public async Task Evaluate_InlineFunctionWithABinaryParameter_ConvertsBetweenTheBinaryTypes(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments(
        "fn($m as map(xs:integer, xs:integer)) { exists($m(17)) }(map { 17: xs:untypedAtomic('234') })",
        "boolean:True"
    )]
    [Arguments(
        "fn($m as map(xs:integer, xs:integer)) { $m(17) instance of xs:integer }(map { 17: xs:untypedAtomic('234') })",
        "boolean:True"
    )]
    [Arguments("fn($a as array(xs:double)) { $a(1) instance of xs:double }([1])", "boolean:True")]
    [Arguments(
        "fn($in as record(x as xs:decimal)) { ($in?x + 1) instance of xs:decimal }(map { 'x': xs:untypedAtomic('3.9') })",
        "boolean:True"
    )]
    [Arguments(
        "fn($in as record(x as xs:decimal*)) { sum($in?x, 0.0) }(map { 'x': ('1', '1.5') ! xs:untypedAtomic(.) })",
        "decimal:2.5"
    )]
    [Arguments(
        "fn($in as record(x as xs:decimal)*) { sum($in?x, 0.0) }(('1', '1.5') ! xs:untypedAtomic(.) ! map { 'x': . })",
        "decimal:2.5"
    )]
    [Arguments(
        "fn($in as record(x as record(y as xs:decimal))) { $in?x?y + 1 }(map { 'x': map { 'y': xs:untypedAtomic('3.9') } })",
        "decimal:4.9"
    )]
    [Arguments(
        "fn($a as record(xx as enum('x', 'y', 'z')*)) { string-join($a?xx, '|') }(map { 'xx': ('z', 'x') ! xs:untypedAtomic(.) })",
        "string:z|x"
    )]
    [Arguments(
        "fn($a as record(x as (xs:string | xs:QName))) { $a?x instance of xs:string }(map { 'x': xs:untypedAtomic('banana') })",
        "boolean:True"
    )]
    [Arguments(
        "fn($a as record(x as (xs:NCName | xs:QName))) { $a?x instance of xs:NCName }(map { 'x': xs:untypedAtomic('banana') })",
        "boolean:True"
    )]
    [Arguments("fn($in as record(x as xs:integer*)) { count($in?x) }(map { 'x': [1, 2, 3] })", "integer:3")]
    [Arguments(
        "fn($in as record(x as xs:positiveInteger)) as xs:negativeInteger { -$in?x }(map { 'x': 5 })",
        "integer:-5"
    )]
    [Arguments(
        "fn($in as record(x as xs:positiveInteger)) as item() { $in?x }(map { 'x': 5 }) instance of xs:positiveInteger",
        "boolean:True"
    )]
    [Arguments(
        "fn($in as record(x as (xs:positiveInteger | xs:negativeInteger))) as (xs:positiveInteger | xs:negativeInteger) { -$in?x }(map { 'x': -5 }) instance of xs:positiveInteger",
        "boolean:True"
    )]
    [Arguments(
        "fn($in as record(x as xs:double*)) { every $i in $in?x satisfies $i instance of xs:double }(map { 'x': (1, xs:float(0.25), 0.5) })",
        "boolean:True"
    )]
    [Arguments(
        "fn($in as record(x as xs:string*)) { every $i in $in?x satisfies $i instance of xs:string }(map { 'x': (xs:anyURI('a'), xs:anyURI('b')) })",
        "boolean:True"
    )]
    [Arguments(
        "fn($in as record(x as xs:anyURI*)) { every $i in $in?x satisfies $i instance of xs:anyURI }(map { 'x': ('a', 'b') })",
        "boolean:True"
    )]
    [Arguments(
        "fn($in as record(x as (xs:string | xs:untypedAtomic))) { $in?x instance of xs:string }(map { 'x': xs:anyURI('http://example.com/') })",
        "boolean:True"
    )]
    [Arguments("fn($in as record(x as enum('a', 'b', 'c'))) { $in?x }(map { 'x': xs:anyURI('a') })", "string:a")]
    [Arguments(
        "fn($in as record(x as xs:anyURI)) { $in?x instance of xs:anyURI }(map { 'x': xs:NCName('output') })",
        "boolean:True"
    )]
    public async Task Evaluate_InlineFunctionWithAStructuredParameter_ConvertsTheMembersAndEntries(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments(
        "fn($k as record(a as xs:int, b as xs:int, d as xs:int?, c as xs:int)) { Q{http://www.w3.org/2005/xpath-functions/map}size($k) }({ 'c': 0, 'a': 0, 'b': 0 })",
        "integer:4"
    )]
    [Arguments(
        "fn($k as record(a as xs:int, b as xs:int, c as xs:int?)) { Q{http://www.w3.org/2005/xpath-functions/map}size($k) }({ 'a': 0, 'b': 0 })",
        "integer:3"
    )]
    public async Task Evaluate_InlineFunctionWithASimpleRecordParameter_FillsTheMissingOptionalFields(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments(
        "some $x as xs:hexBinary in xs:base64Binary('AQ==') satisfies $x instance of xs:hexBinary",
        "boolean:True"
    )]
    [Arguments(
        "every $x as xs:base64Binary in xs:hexBinary('01') satisfies $x instance of xs:base64Binary",
        "boolean:True"
    )]
    public async Task Evaluate_QuantifiedBindingWithABinaryType_ConvertsTheItem(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("(13e0 coerce as xs:decimal) coerce as xs:integer", "integer:13")]
    public async Task Evaluate_CoerceAsAnIntegerValuedDecimal_RelabelsItAsAnInteger(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("let $f := (op('+'), op('-'))(12, ?) return string-join($f(5) ! string(), ',')", "string:17,7")]
    public async Task Evaluate_PartialApplicationOfASequenceOfFunctions_AppliesEachFunction(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("partial-apply(string-length#1, { 1: ('a', 'b') })")]
    public async Task Evaluate_PartialApplyWithASequenceArgument_RaisesATypeError(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("fn($x as xs:decimal) { $x }(xs:double('INF'))")]
    [Arguments("fn($x as xs:integer) { $x }(1.5e0)")]
    [Arguments("fn($a as array(xs:integer)) { $a }(['a'])")]
    [Arguments("fn($in as record(x as xs:integer)) { $in }(map { 'x': 'a' })")]
    [Arguments("fn($m as map(xs:integer, xs:integer)) { $m }(map { 17: xs:untypedAtomic('abc') })")]
    public async Task Evaluate_InlineFunctionWithAParameterThatDoesNotCoerce_RaisesAnError(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsNotEqualTo(string.Empty);

    [Test]
    [Arguments("function($x as xs:decimal) { $x instance of xs:decimal }(1e0)")]
    [Arguments("function($in as xs:base64Binary) { $in }(xs:hexBinary('01'))")]
    public async Task Evaluate_InlineFunctionUnderXPath31_StillRejectsTheValuesOfXPath40(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V31)).IsEqualTo("XPTY0004");

    private static string Run(string expression) => FunctionItemFixture.Run(expression, version: XPathVersion.V40);
}
