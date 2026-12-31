namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

/// <summary>The coercion rules of XPath 4.0 applied to the declared item type of <see langword="for"/> and quantified bindings (issue 3468).</summary>
public class BindingCoercionTests
{
    [Test]
    [Arguments("for $i as xs:string in xs:untypedAtomic('input') return $i instance of xs:string", "boolean:True")]
    [Arguments(
        "every $t in (for $t as xs:double in (1, 1e2, 0.3) return $t instance of xs:double) satisfies $t",
        "boolean:True"
    )]
    [Arguments("string-join(for $t as xs:double in (1, 2) return string($t), ',')", "string:1,2")]
    [Arguments("for $a as xs:integer in parse-xml('<a>12</a>') return $a + 1", "integer:13")]
    [Arguments("string-join(for $a as xs:integer in ([1], [2]) return string($a), ',')", "string:1,2")]
    [Arguments("for $e as enum('a', 'b') in xs:untypedAtomic('b') return $e", "string:b")]
    [Arguments("for $u as xs:anyURI in 'a' return $u instance of xs:anyURI", "boolean:True")]
    [Arguments("for $p as xs:positiveInteger in 3 return $p instance of xs:positiveInteger", "boolean:True")]
    public async Task Evaluate_ForWithATypedBinding_AppliesTheCoercionRules(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("some $x as xs:double in (1, 2) satisfies $x instance of xs:double", "boolean:True")]
    [Arguments("every $x as xs:double in (1, 2.5) satisfies $x instance of xs:double", "boolean:True")]
    [Arguments("every $x as xs:anyURI in ('a', 'b') satisfies $x instance of xs:anyURI", "boolean:True")]
    [Arguments("some $a as xs:integer in parse-xml('<a>12</a>') satisfies $a eq 12", "boolean:True")]
    [Arguments("every $a as xs:integer in parse-xml('<a>12</a>') satisfies $a eq 12", "boolean:True")]
    [Arguments("some $a as xs:integer in ([1], [2]), $b as xs:integer in 1 to 5 satisfies $a eq $b", "boolean:True")]
    [Arguments("every $a as xs:integer in ([1], [2]), $b as xs:integer in 1 to 5 satisfies $a eq $b", "boolean:False")]
    public async Task Evaluate_QuantifiedWithATypedBinding_AppliesTheCoercionRules(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("for $i as xs:integer in 'a' return $i")]
    [Arguments("for $i as xs:integer in 1.5 return $i")]
    [Arguments("for $e as enum('a', 'b') in xs:untypedAtomic('z') return $e")]
    [Arguments("for $i as xs:byte in 500 return $i")]
    [Arguments("some $i as xs:integer in 'a' satisfies true()")]
    [Arguments("every $i as xs:double in 'a' satisfies true()")]
    [Arguments("some $i as xs:integer in [1, 2] satisfies true()")]
    public async Task Evaluate_ForAndQuantifiedWithATypedBinding_RejectsAnItemThatDoesNotCoerce(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("for $i as xs:integer in xs:untypedAtomic('abc') return $i", "FORG0001")]
    [Arguments("some $i as xs:double in xs:untypedAtomic('abc') satisfies true()", "FORG0001")]
    public async Task Evaluate_ForAndQuantifiedWithATypedBinding_ReportsTheCastErrorOfAnUntypedItem(
        string expression,
        string code
    ) => await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo(code);

    [Test]
    [Arguments("function($u as xs:anyURI) { $u instance of xs:anyURI }('a')", "boolean:True")]
    [Arguments("let $u as xs:anyURI := 'http://www.example.org/' return $u instance of xs:anyURI", "boolean:True")]
    [Arguments("let $u as xs:string := xs:anyURI('a') return $u instance of xs:string", "boolean:True")]
    public async Task Evaluate_AnXsStringWhereXsAnyUriIsRequired_IsConvertedToAUri(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    private static string Run(string expression) => FunctionItemFixture.Run(expression, version: XPathVersion.V40);
}
