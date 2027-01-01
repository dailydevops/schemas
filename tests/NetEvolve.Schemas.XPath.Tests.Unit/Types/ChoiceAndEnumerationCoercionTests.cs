namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

/// <summary>Coercion of untyped, URI, and node values to the choice item types and enumeration types of XPath 4.0 (issue 3411).</summary>
public class ChoiceAndEnumerationCoercionTests
{
    [Test]
    [Arguments("let $x as enum('a', 'b', 'c', 'd') := parse-xml('<_>d</_>') return $x", "string:d")]
    [Arguments("let $x as enum('a', 'b') := xs:untypedAtomic('b') return $x", "string:b")]
    [Arguments("let $x as enum('a', 'b') := xs:untypedAtomic('b') return $x instance of xs:string", "boolean:True")]
    [Arguments("let $x as enum('a', 'b') := xs:anyURI('a') return $x instance of xs:string", "boolean:True")]
    [Arguments("let $x as enum('a', 'b') := xs:anyURI('a') return $x", "string:a")]
    [Arguments("let $x as enum('a', 'b') := parse-xml('<r><e>b</e></r>')/r/e return $x", "string:b")]
    [Arguments("let $x as enum('a', 'b') := parse-xml('<r k=\"b\"/>')/r/@k return $x", "string:b")]
    [Arguments("let $x as enum('a', 'b') := parse-xml('<r><!--b--></r>')/r/comment() return $x", "string:b")]
    [Arguments("let $x as enum('a', 'b') := 'a' return $x", "string:a")]
    [Arguments("let $x as enum('a', 'b') := xs:token('a') return $x", "string:a")]
    [Arguments("let $x as enum('a', 'b') := ['b'] return $x", "string:b")]
    [Arguments("let $x as enum('a', 'b')? := () return count($x)", "integer:0")]
    [Arguments("let $x as enum('a', 'b')* := [(), 'b', 'a'] return string-join($x, ',')", "string:b,a")]
    [Arguments("let $x as enum('a', 'b')+ := ['a', 'b'] return string-join($x, ',')", "string:a,b")]
    [Arguments(
        "let $x as enum('a', 'b')* := (xs:untypedAtomic('a'), xs:anyURI('b'), 'a') return string-join($x, ',')",
        "string:a,b,a"
    )]
    public async Task Evaluate_LetWithAnEnumerationType_CoercesUntypedUriAndNodeValues(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("let $x as enum('a', 'b') := xs:untypedAtomic('z') return $x")]
    [Arguments("let $x as enum('a', 'b') := xs:anyURI('z') return $x")]
    [Arguments("let $x as enum('a', 'b') := parse-xml('<_>z</_>') return $x")]
    [Arguments("let $x as enum('a', 'b') := xs:untypedAtomic('A') return $x")]
    [Arguments("let $x as enum('a', 'b') := xs:untypedAtomic(' a') return $x")]
    [Arguments("let $x as enum('1') := 1 return $x")]
    [Arguments("let $x as enum('true') := true() return $x")]
    [Arguments("let $x as enum('a') := xs:QName('a') return $x")]
    [Arguments("let $x as enum('a', 'b') := ('a', 'b') return $x")]
    [Arguments("let $x as enum('a', 'b') := () return $x")]
    [Arguments("let $x as enum('a', 'b')+ := () return $x")]
    [Arguments("let $x as enum('a', 'b')? := (xs:untypedAtomic('a'), xs:untypedAtomic('b')) return $x")]
    [Arguments("let $x as enum('a', 'b') := [] return $x")]
    [Arguments("let $x as enum('a', 'b') := ['a', 'b'] return $x")]
    [Arguments("let $x as enum('a', 'b') := ['z'] return $x")]
    public async Task Evaluate_LetWithAnEnumerationType_RejectsAValueOutsideTheEnumeration(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("let $x as enum('a') := xs:untypedAtomic('a') return $x instance of xs:untypedAtomic", "boolean:False")]
    [Arguments("xs:untypedAtomic('a') instance of enum('a')", "boolean:False")]
    [Arguments("xs:anyURI('a') instance of (enum('a') | xs:integer)", "boolean:False")]
    public async Task Evaluate_CoercionToAnEnumerationType_ConvertsToXsString_WhileInstanceOfDoesNot(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("xs:untypedAtomic('a') treat as enum('a')")]
    [Arguments("xs:anyURI('a') treat as enum('a')")]
    [Arguments("xs:untypedAtomic('1') treat as (xs:integer | xs:string)")]
    public async Task Treat_UntypedOrUriValue_IsNotCoerced(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPDY0050");

    [Test]
    [Arguments(
        "let $x as (xs:integer | xs:string) := parse-xml('<a>23</a>') return $x instance of xs:integer",
        "boolean:True"
    )]
    [Arguments("let $x as (xs:integer | xs:string) := parse-xml('<a>23</a>') return $x", "integer:23")]
    [Arguments(
        "let $x as (xs:string | xs:integer) := xs:untypedAtomic('1') return $x instance of xs:string",
        "boolean:True"
    )]
    [Arguments(
        "let $x as (xs:integer | xs:string) := xs:untypedAtomic('1') return $x instance of xs:integer",
        "boolean:True"
    )]
    [Arguments(
        "let $x as (xs:integer | xs:string) := xs:untypedAtomic('abc') return $x instance of xs:string",
        "boolean:True"
    )]
    [Arguments("let $x as (xs:integer | xs:string) := xs:untypedAtomic('abc') return $x", "string:abc")]
    [Arguments(
        "let $x as (xs:QName | xs:string) := xs:untypedAtomic('p') return $x instance of xs:string",
        "boolean:True"
    )]
    [Arguments(
        "let $x as (xs:short | xs:integer) := xs:untypedAtomic('100000') return $x instance of xs:integer",
        "boolean:True"
    )]
    [Arguments(
        "let $x as (xs:short | xs:integer) := xs:untypedAtomic('12') return $x instance of xs:short",
        "boolean:True"
    )]
    [Arguments("let $x as (xs:integer | xs:string) := xs:anyURI('u') return $x instance of xs:string", "boolean:True")]
    [Arguments("let $x as (xs:integer | xs:anyURI) := xs:anyURI('u') return $x instance of xs:anyURI", "boolean:True")]
    [Arguments("let $x as (xs:double | xs:string) := 1 return $x instance of xs:double", "boolean:True")]
    [Arguments(
        "let $x as (xs:date | xs:integer) := xs:untypedAtomic('2024-01-02') return $x instance of xs:date",
        "boolean:True"
    )]
    [Arguments(
        "let $x as (xs:date | xs:integer) := xs:untypedAtomic('7') return $x instance of xs:integer",
        "boolean:True"
    )]
    [Arguments("let $x as (xs:integer | map(*)) := parse-xml('<a>5</a>') return $x", "integer:5")]
    [Arguments("let $x as (xs:integer | map(*)) := map{'a': 1} return $x?a", "integer:1")]
    [Arguments("let $x as (xs:integer | array(*)) := parse-xml('<a>5</a>') return $x", "integer:5")]
    [Arguments(
        "let $x as (enum('a') | xs:integer) := xs:untypedAtomic('a') return $x instance of xs:string",
        "boolean:True"
    )]
    [Arguments(
        "let $x as (enum('a') | xs:integer) := xs:untypedAtomic('5') return $x instance of xs:integer",
        "boolean:True"
    )]
    [Arguments(
        "let $x as ((xs:integer | xs:date) | xs:string) := xs:untypedAtomic('7') return $x instance of xs:integer",
        "boolean:True"
    )]
    [Arguments("let $x as (xs:integer | xs:string)? := () return count($x)", "integer:0")]
    public async Task Evaluate_LetWithAChoiceType_CoercesToTheFirstAlternativeThatSucceeds(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments(
        "let $x as (xs:string | xs:integer)* := (parse-xml('<a>23</a>'), 17) return string-join(for $i in $x return if ($i instance of xs:string) then 's' else 'i', '')",
        "string:si"
    )]
    [Arguments(
        "let $d := parse-xml('<d><e>1</e><f>24</f></d>')/d let $x as (xs:integer | element(e))* := ($d/e, $d/f) return (if ($x[1] instance of element(e)) then 'n' else 'a') || (if ($x[2] instance of xs:integer) then 'i' else 'x')",
        "string:ni"
    )]
    [Arguments(
        "let $x as (xs:integer | xs:string)* := (xs:untypedAtomic('1'), 'a', xs:anyURI('u'), 2) return string-join(for $i in $x return if ($i instance of xs:integer) then 'i' else 's', '')",
        "string:issi"
    )]
    [Arguments(
        "let $x as (xs:integer | xs:string)+ := ['1', 2] return string-join(for $i in $x return if ($i instance of xs:integer) then 'i' else 's', '')",
        "string:si"
    )]
    [Arguments("let $x as (xs:integer | xs:string)* := () return count($x)", "integer:0")]
    public async Task Evaluate_LetWithAChoiceTypeAndAnOccurrenceIndicator_CoercesEachItem(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("let $x as (xs:integer | xs:date) := 'abc' return $x")]
    [Arguments("let $x as (xs:integer | xs:date) := xs:untypedAtomic('abc') return $x")]
    [Arguments("let $x as (xs:integer | xs:date) := 1.5 return $x")]
    [Arguments("let $x as (xs:integer | xs:string) := (1, 2) return $x")]
    [Arguments("let $x as (xs:integer | xs:string)+ := () return $x")]
    [Arguments("let $x as (xs:integer | xs:string)? := ('a', 'b') return $x")]
    [Arguments("let $x as (xs:integer | xs:string) := [] return $x")]
    [Arguments("let $x as (xs:integer | xs:string) := [1, 2] return $x")]
    [Arguments("let $x as (xs:integer | map(*)) := fn:abs#1 return $x")]
    [Arguments("let $x as (enum('a') | xs:integer) := xs:untypedAtomic('z') return $x")]
    [Arguments("let $x as (enum('a') | xs:date) := 1 return $x")]
    public async Task Evaluate_LetWithAChoiceType_RejectsAValueThatNoAlternativeAccepts(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("let $x as (xs:integer | xs:string) := map{'a': 1} return $x")]
    [Arguments("let $x as (xs:integer | xs:string) := fn:abs#1 return $x")]
    [Arguments("let $x as enum('a', 'b') := map{'a': 'a'} return $x")]
    public async Task Evaluate_LetWithAChoiceOfAtomicTypes_RaisesTheAtomizationErrorOfAFunctionItem(
        string expression
    ) => await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("FOTY0013");

    [Test]
    [Arguments("function($v as enum('a', 'b')) { $v }(xs:untypedAtomic('b'))", "string:b")]
    [Arguments("function($v as enum('a', 'b')) { $v instance of xs:string }(xs:anyURI('b'))", "boolean:True")]
    [Arguments(
        "function($v as (xs:integer | xs:string)) { $v instance of xs:integer }(xs:untypedAtomic('7'))",
        "boolean:True"
    )]
    [Arguments(
        "function($v as (xs:integer | xs:string)) { $v instance of xs:integer }(parse-xml('<a>7</a>'))",
        "boolean:True"
    )]
    [Arguments("function() as enum('a', 'b') { xs:untypedAtomic('b') }()", "string:b")]
    [Arguments(
        "function() as (xs:integer | xs:string) { xs:untypedAtomic('7') }() instance of xs:integer",
        "boolean:True"
    )]
    [Arguments("let $f := function($v as xs:string) as enum('a', 'b') { $v } return $f(xs:anyURI('a'))", "string:a")]
    [Arguments("let $m as map(xs:string, enum('a', 'b')) := map{'k': xs:untypedAtomic('b')} return $m?k", "string:b")]
    [Arguments("let $m as map(enum('a', 'b'), xs:integer) := map{xs:untypedAtomic('b'): 1} return $m?b", "integer:1")]
    [Arguments(
        "let $m as map(xs:string, (xs:integer | xs:string)) := map{'k': xs:untypedAtomic('7')} return $m?k",
        "integer:7"
    )]
    [Arguments("let $a as array(enum('a', 'b')) := [xs:untypedAtomic('b')] return $a?1", "string:b")]
    [Arguments("let $r as record(k as enum('a', 'b')) := map{'k': xs:untypedAtomic('b')} return $r?k", "string:b")]
    [Arguments(
        "let $r as record(k as (xs:integer | xs:string)) := map{'k': xs:untypedAtomic('7')} return $r?k",
        "integer:7"
    )]
    [Arguments("let $x as enum('a', 'b') := (let $n := parse-xml('<_>a</_>') return $n) return $x", "string:a")]
    public async Task Evaluate_CoercionToAChoiceOrEnumerationType_AppliesToEveryEntryPoint(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("function($v as enum('a', 'b')) { $v }(xs:untypedAtomic('z'))")]
    [Arguments("function() as enum('a', 'b') { xs:untypedAtomic('z') }()")]
    [Arguments("let $m as map(xs:string, enum('a', 'b')) := map{'k': xs:untypedAtomic('z')} return $m")]
    [Arguments("let $a as array(enum('a', 'b')) := [xs:untypedAtomic('z')] return $a")]
    public async Task Evaluate_CoercionToAnEnumerationTypeInAnEntryPoint_RejectsAValueOutsideTheEnumeration(
        string expression
    ) => await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments(
        "let $x as (record(x as xs:positiveInteger, y as xs:negativeInteger) | record(y as xs:positiveInteger, x as xs:negativeInteger))* := {'x': -1, 'y': +1} return ($x?x instance of xs:negativeInteger, $x?y instance of xs:positiveInteger)",
        "boolean:True"
    )]
    public async Task Evaluate_LetWithAChoiceOfRecordTypes_RelabelsTheFieldsOfTheMatchingAlternative(
        string expression,
        string expected
    ) => await Assert.That(Run(expression).StartsWith(expected, StringComparison.Ordinal)).IsTrue();

    [Test]
    [Arguments(
        "let $x as ((array(xs:integer)) | xs:date) := [xs:untypedAtomic('1')] return $x?1 instance of xs:integer",
        "boolean:True"
    )]
    [Arguments(
        "let $x as ((array(xs:integer) | xs:date) | xs:boolean) := [xs:untypedAtomic('1')] return $x?1 instance of xs:integer",
        "boolean:True"
    )]
    [Arguments(
        "let $x as (array(xs:integer) | xs:string)* := ('a', [xs:untypedAtomic('1')]) return count($x)",
        "integer:2"
    )]
    [Arguments("let $x as (array(xs:integer) | xs:string) := [xs:untypedAtomic('abc')] return $x", "string:abc")]
    public async Task Evaluate_LetWithAChoiceOfAStructuredType_CoercesByTheFirstAlternativeThatAccepts(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("let $x as (array(xs:integer) | xs:date) := 'x' return $x", "XPTY0004")]
    [Arguments("let $x as (array(xs:integer) | xs:string)+ := () return $x", "XPTY0004")]
    [Arguments("let $x as (array(xs:integer) | xs:string) := map{} return $x", "FOTY0013")]
    public async Task Evaluate_LetWithAChoiceOfAStructuredType_RaisesTheCoercionError(string expression, string code) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo(code);

    private static string Run(string expression) => FunctionItemFixture.Run(expression, version: XPathVersion.V40);

    [Test]
    [Arguments("let $f as function() as enum('a') := function() as xs:string { 'z' } return $f()")]
    [Arguments("let $f as function() as (xs:integer | xs:date) := function() as xs:string { 'z' } return $f()")]
    public async Task Evaluate_FunctionItemWithAResultThatIsNoSubtype_RaisesXPTY0004(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("(function() as xs:string { 'a' }) instance of function() as enum('a')", "boolean:False")]
    [Arguments("(function() as enum('a', 'b') { 'a' }) instance of function() as enum('a')", "boolean:False")]
    [Arguments("(function() as enum('a') { 'a' }) instance of function() as enum('a', 'b')", "boolean:True")]
    [Arguments("(function() as enum('a') { 'a' }) instance of function() as xs:string", "boolean:True")]
    [Arguments("(function() as enum('a') { 'a' }) instance of function() as (xs:string | xs:integer)", "boolean:True")]
    [Arguments("(function() as xs:integer { 1 }) instance of function() as (xs:string | xs:integer)", "boolean:True")]
    [Arguments("(function() as (xs:string | xs:integer) { 1 }) instance of function() as xs:integer", "boolean:False")]
    [Arguments(
        "(function() as (xs:integer | xs:date) { 1 }) instance of function() as (xs:date | xs:integer | xs:string)",
        "boolean:True"
    )]
    [Arguments("(function($v as enum('a', 'b')) { $v }) instance of function(enum('a')) as item()*", "boolean:False")]
    [Arguments("(function($v as enum('a')) { $v }) instance of function(enum('a')) as item()*", "boolean:True")]
    public async Task Evaluate_InstanceOfFunctionTestWithAChoiceOrEnumerationType_ComparesTheSignatures(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);
}
