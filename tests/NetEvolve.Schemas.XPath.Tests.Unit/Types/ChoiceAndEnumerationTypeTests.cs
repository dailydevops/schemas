namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

/// <summary>Matching of the choice item types and enumeration types of XPath 4.0 by <c>instance of</c> and <c>treat as</c>.</summary>
public class ChoiceAndEnumerationTypeTests
{
    [Test]
    [Arguments("1 instance of (xs:integer | xs:string)", "boolean:True")]
    [Arguments("'a' instance of (xs:integer | xs:string)", "boolean:True")]
    [Arguments("1.5 instance of (xs:integer | xs:string)", "boolean:False")]
    [Arguments("xs:date('2024-01-02') instance of (xs:integer | xs:string)", "boolean:False")]
    [Arguments("1 instance of (xs:decimal | xs:string)", "boolean:True")]
    [Arguments("1 instance of (xs:string | xs:decimal | xs:date)", "boolean:True")]
    [Arguments("xs:date('2024-01-02') instance of (xs:string | xs:decimal | xs:date)", "boolean:True")]
    [Arguments("1e0 instance of (xs:string | xs:decimal | xs:date)", "boolean:False")]
    [Arguments("1 instance of (xs:integer | xs:integer)", "boolean:True")]
    [Arguments("1 instance of (xs:integer)", "boolean:True")]
    [Arguments("1 instance of ((xs:string | xs:date) | xs:integer)", "boolean:True")]
    [Arguments("1 instance of ((xs:string | xs:date) | xs:double)", "boolean:False")]
    [Arguments("1 instance of (xs:numeric | xs:string)", "boolean:True")]
    public async Task InstanceOf_ChoiceOfAtomicTypes_MatchesAnyAlternative(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("map{} instance of (map(*) | array(*))", "boolean:True")]
    [Arguments("[] instance of (map(*) | array(*))", "boolean:True")]
    [Arguments("1 instance of (map(*) | array(*))", "boolean:False")]
    [Arguments("fn:abs#1 instance of (map(*) | array(*))", "boolean:False")]
    [Arguments("fn:abs#1 instance of (map(*) | function(*))", "boolean:True")]
    [Arguments("parse-xml('<a/>')/a instance of (element() | text())", "boolean:True")]
    [Arguments("parse-xml('<a/>')/a instance of (attribute() | text())", "boolean:False")]
    [Arguments("parse-xml('<a/>')/a instance of (element(a) | text())", "boolean:True")]
    [Arguments("parse-xml('<a/>')/a instance of (element(b) | text())", "boolean:False")]
    [Arguments("parse-xml('<a/>')/a instance of (element(b) | element(a))", "boolean:True")]
    [Arguments("parse-xml('<a/>')/a instance of (xs:string | element())", "boolean:True")]
    [Arguments("1 instance of (xs:string | element())", "boolean:False")]
    [Arguments("map{'a': 1} instance of (map(xs:string, xs:integer) | array(*))", "boolean:True")]
    [Arguments("map{'a': 'x'} instance of (map(xs:string, xs:integer) | array(*))", "boolean:False")]
    [Arguments("map{'a': 1} instance of (record(a as xs:integer) | xs:string)", "boolean:True")]
    [Arguments("1 instance of (item() | xs:string)", "boolean:True")]
    public async Task InstanceOf_ChoiceOfOtherItemTypes_MatchesAnyAlternative(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("() instance of (xs:integer | xs:string)", "boolean:False")]
    [Arguments("() instance of (xs:integer | xs:string)?", "boolean:True")]
    [Arguments("() instance of (xs:integer | xs:string)*", "boolean:True")]
    [Arguments("() instance of (xs:integer | xs:string)+", "boolean:False")]
    [Arguments("1 instance of (xs:integer | xs:string)?", "boolean:True")]
    [Arguments("(1, 'a') instance of (xs:integer | xs:string)?", "boolean:False")]
    [Arguments("(1, 'a') instance of (xs:integer | xs:string)", "boolean:False")]
    [Arguments("(1, 'a') instance of (xs:integer | xs:string)*", "boolean:True")]
    [Arguments("(1, 'a') instance of (xs:integer | xs:string)+", "boolean:True")]
    [Arguments("(1, 'a', 2.5) instance of (xs:integer | xs:string)*", "boolean:False")]
    [Arguments("(1, 'a', 2.5) instance of (xs:integer | xs:string | xs:decimal)*", "boolean:True")]
    [Arguments("(parse-xml('<r><a/><b/></r>')/r/*, 1) instance of (element() | xs:integer)+", "boolean:True")]
    [Arguments("(parse-xml('<r><a/><b/></r>')/r/*, 1) instance of (element(a) | xs:integer)+", "boolean:False")]
    [Arguments("(map{}, []) instance of (map(*) | array(*))*", "boolean:True")]
    [Arguments("(map{}, [], 1) instance of (map(*) | array(*))*", "boolean:False")]
    public async Task InstanceOf_ChoiceWithAnOccurrenceIndicator_AppliesItToTheSequence(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("map{'a': 1} instance of map(xs:string, (xs:integer | xs:string))", "boolean:True")]
    [Arguments("map{'a': 1.5} instance of map(xs:string, (xs:integer | xs:string))", "boolean:False")]
    [Arguments("map{'a': (1, 'b')} instance of map(xs:string, (xs:integer | xs:string)*)", "boolean:True")]
    [Arguments("map{'a': (1, 'b')} instance of map(xs:string, (xs:integer | xs:string))", "boolean:False")]
    [Arguments("map{'a': 1} instance of map((xs:integer | xs:string), xs:integer)", "boolean:True")]
    [Arguments("map{1: 1, 'a': 2} instance of map((xs:integer | xs:string), xs:integer)", "boolean:True")]
    [Arguments("map{1: 1, 'a': 2} instance of map(xs:string, xs:integer)", "boolean:False")]
    [Arguments("map{1: 1, 1.5: 2} instance of map((xs:integer | xs:string), xs:integer)", "boolean:False")]
    [Arguments("map{1.5: 1} instance of map((xs:integer | xs:string), xs:integer)", "boolean:False")]
    [Arguments("map{} instance of map((xs:integer | xs:string), xs:integer)", "boolean:True")]
    [Arguments("map{'a': 'x'} instance of map((xs:integer | xs:string), xs:integer)", "boolean:False")]
    [Arguments(
        "map{1: 1, true(): 2} instance of map(((xs:integer | xs:string) | xs:boolean), xs:integer)",
        "boolean:True"
    )]
    [Arguments("map{1: 1} instance of map((xs:integer | xs:string), xs:integer)?", "boolean:True")]
    [Arguments("map{1: 1} instance of map(xs:anyAtomicType, xs:integer)", "boolean:True")]
    [Arguments(
        "function($m as map((xs:integer | xs:string), xs:integer)) as xs:integer { 1 } instance of function(map((xs:integer | xs:string), xs:integer)) as xs:integer",
        "boolean:True"
    )]
    [Arguments("[1, 'b'] instance of array((xs:integer | xs:string))", "boolean:True")]
    [Arguments("[1, 2.5] instance of array((xs:integer | xs:string))", "boolean:False")]
    [Arguments(
        "map{'a': 1, 'b': 'x'} instance of record(a as (xs:integer | xs:string), b as (xs:integer | xs:string))",
        "boolean:True"
    )]
    [Arguments("map{'a': 1.5} instance of record(a as (xs:integer | xs:string))", "boolean:False")]
    public async Task InstanceOf_ChoiceNestedInAnotherType_Matches(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("'red' instance of enum('red', 'green', 'blue')", "boolean:True")]
    [Arguments("'green' instance of enum('red', 'green', 'blue')", "boolean:True")]
    [Arguments("'blue' instance of enum('red', 'green', 'blue')", "boolean:True")]
    [Arguments("'yellow' instance of enum('red', 'green', 'blue')", "boolean:False")]
    [Arguments("'Red' instance of enum('red', 'green', 'blue')", "boolean:False")]
    [Arguments("'red ' instance of enum('red', 'green', 'blue')", "boolean:False")]
    [Arguments("'' instance of enum('red', '')", "boolean:True")]
    [Arguments("'' instance of enum('red')", "boolean:False")]
    [Arguments("'a' instance of enum('a')", "boolean:True")]
    [Arguments("'a' instance of enum(\"a\")", "boolean:True")]
    [Arguments("'it''s' instance of enum('it''s')", "boolean:True")]
    [Arguments("'a' instance of enum('a', 'a')", "boolean:True")]
    [Arguments("'ä' instance of enum('ä')", "boolean:True")]
    [Arguments("'a&b' instance of enum('a&b')", "boolean:True")]
    [Arguments("'a&b' instance of enum('a')", "boolean:False")]
    public async Task InstanceOf_EnumerationType_MatchesTheEnumeratedStrings(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("xs:untypedAtomic('red') instance of enum('red', 'green')", "boolean:False")]
    [Arguments("xs:anyURI('red') instance of enum('red', 'green')", "boolean:False")]
    [Arguments("1 instance of enum('1')", "boolean:False")]
    [Arguments("true() instance of enum('true')", "boolean:False")]
    [Arguments("xs:QName('red') instance of enum('red')", "boolean:False")]
    [Arguments("parse-xml('<red/>')/red instance of enum('red')", "boolean:False")]
    [Arguments("map{'red': 1} instance of enum('red')", "boolean:False")]
    [Arguments("['red'] instance of enum('red')", "boolean:False")]
    [Arguments("xs:token('red') instance of enum('red')", "boolean:True")]
    [Arguments("xs:NCName('red') instance of enum('red')", "boolean:True")]
    [Arguments("xs:normalizedString('red') instance of enum('red')", "boolean:True")]
    public async Task InstanceOf_EnumerationType_NeedsAnXsStringWhateverItsAnnotation(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("() instance of enum('a')", "boolean:False")]
    [Arguments("() instance of enum('a')?", "boolean:True")]
    [Arguments("() instance of enum('a')*", "boolean:True")]
    [Arguments("() instance of enum('a')+", "boolean:False")]
    [Arguments("('a', 'b') instance of enum('a', 'b')", "boolean:False")]
    [Arguments("('a', 'b') instance of enum('a', 'b')*", "boolean:True")]
    [Arguments("('a', 'b') instance of enum('a', 'b')+", "boolean:True")]
    [Arguments("('a', 'b') instance of enum('a')*", "boolean:False")]
    [Arguments("'a' instance of enum('a', 'b')?", "boolean:True")]
    [Arguments("('a', 'b') instance of enum('a', 'b')?", "boolean:False")]
    public async Task InstanceOf_EnumerationTypeWithAnOccurrenceIndicator_AppliesItToTheSequence(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("'a' instance of (enum('a') | xs:integer)", "boolean:True")]
    [Arguments("1 instance of (enum('a') | xs:integer)", "boolean:True")]
    [Arguments("'b' instance of (enum('a') | xs:integer)", "boolean:False")]
    [Arguments("'' instance of (xs:NCName | enum(''))", "boolean:True")]
    [Arguments("'a' instance of (xs:NCName | enum(''))", "boolean:False")]
    [Arguments("xs:NCName('a') instance of (xs:NCName | enum(''))", "boolean:True")]
    [Arguments("'b' instance of (enum('a') | enum('b'))", "boolean:True")]
    [Arguments("'c' instance of (enum('a') | enum('b'))", "boolean:False")]
    [Arguments("map{'k': 'a'} instance of map(xs:string, enum('a', 'b'))", "boolean:True")]
    [Arguments("map{'k': 'c'} instance of map(xs:string, enum('a', 'b'))", "boolean:False")]
    [Arguments("['a', 'b'] instance of array(enum('a', 'b'))", "boolean:True")]
    [Arguments("['a', 'c'] instance of array(enum('a', 'b'))", "boolean:False")]
    [Arguments("map{'k': 'a'} instance of record(k as enum('a', 'b'))", "boolean:True")]
    [Arguments("map{'k': 'c'} instance of record(k as enum('a', 'b'))", "boolean:False")]
    public async Task InstanceOf_EnumerationTypeCombinedWithOtherTypes_Matches(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("1 treat as (xs:integer | xs:string)", "1")]
    [Arguments("'a' treat as (xs:integer | xs:string)", "'a'")]
    [Arguments("() treat as (xs:integer | xs:string)?", "()")]
    [Arguments("(1, 'a') treat as (xs:integer | xs:string)+", "(1, 'a')")]
    [Arguments("map{} treat as (map(*) | array(*))", "map{}")]
    [Arguments("'red' treat as enum('red', 'green')", "'red'")]
    [Arguments("() treat as enum('red')?", "()")]
    [Arguments("('red', 'green') treat as enum('red', 'green')*", "('red', 'green')")]
    [Arguments("'x' treat as (enum('x') | xs:integer)", "'x'")]
    public async Task Treat_ChoiceOrEnumerationType_ReturnsAMatchingOperand(string expression, string operand) =>
        await Assert.That(Run(expression)).IsEqualTo(Run(operand));

    [Test]
    [Arguments("1.5 treat as (xs:integer | xs:string)")]
    [Arguments("() treat as (xs:integer | xs:string)")]
    [Arguments("(1, 'a') treat as (xs:integer | xs:string)")]
    [Arguments("(1, 'a') treat as (xs:integer | xs:string)?")]
    [Arguments("(1, 2.5) treat as (xs:integer | xs:string)*")]
    [Arguments("[] treat as (map(*) | xs:string)")]
    [Arguments("'yellow' treat as enum('red', 'green')")]
    [Arguments("() treat as enum('red')")]
    [Arguments("('red', 'blue') treat as enum('red', 'green')*")]
    [Arguments("xs:untypedAtomic('red') treat as enum('red', 'green')")]
    [Arguments("1 treat as enum('1')")]
    [Arguments("'z' treat as (enum('x') | xs:integer)")]
    public async Task Treat_ChoiceOrEnumerationType_ThatDoesNotMatch_FailsWithXPDY0050(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPDY0050");

    [Test]
    [Arguments("1 instance of (xs:integer | xs:string)")]
    [Arguments("() instance of (xs:integer | xs:string)?")]
    [Arguments("1 treat as (xs:integer | xs:string)")]
    [Arguments("'a' instance of enum('a')")]
    [Arguments("() instance of enum('a')?")]
    [Arguments("'a' treat as enum('a')")]
    public async Task Compile_ChoiceAndEnumerationTypes_InVersion31_FailsWithXPST0003(string expression)
    {
        var parsed = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V31, out _, out var diagnostic);

        await Assert.That(parsed).IsFalse();
        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("function($v as (xs:integer | xs:string)) { $v }(1)", "integer:1")]
    [Arguments("function($v as (xs:integer | xs:string)) { $v }('a')", "string:a")]
    [Arguments("function($v as enum('a', 'b')) { $v }('a')", "string:a")]
    [Arguments("function($v as (xs:integer | xs:string)?) { count($v) }(())", "integer:0")]
    [Arguments("function($v as xs:string) as enum('a', 'b') { $v }('a')", "string:a")]
    public async Task Evaluate_ChoiceAndEnumerationTypesInAnInlineFunctionSignature_Bind(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("function($v as enum('a', 'b')) { $v }('c')")]
    [Arguments("function($v as (xs:integer | xs:string)) { $v }(1.5)")]
    public async Task Evaluate_AnArgumentOutsideAChoiceOrEnumerationType_IsATypeError(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    private static string Run(string expression) => FunctionItemFixture.Run(expression, version: XPathVersion.V40);
}
