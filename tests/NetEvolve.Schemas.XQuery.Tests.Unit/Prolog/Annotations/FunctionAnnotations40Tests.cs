namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Annotations;

using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// XQuery 4.0 keeps the annotations of declared and inline functions, returns them from <c>fn:function-annotations</c>, and matches them in function tests;
/// XQuery 3.1 and lower keep their grammar.
/// </summary>
public class FunctionAnnotations40Tests
{
    private const string Xq = "http://www.w3.org/2012/xquery";
    private const string Local = "http://www.w3.org/2005/xquery-local-functions";

    [Test]
    [Arguments("declare %a:translucent(true()) function local:foo() { 'bar' }; local:foo()", "bar")]
    [Arguments("declare %a:translucent( true ( ) ) function local:foo() { 'bar' }; local:foo()", "bar")]
    [Arguments(
        "declare %a:translucent( (:x:) false (:y:) ( (:z:) ) ) function local:foo() { 'bar' }; local:foo()",
        "bar"
    )]
    [Arguments("declare %a:translucent(true(), 12, false(), 'xyz') function local:foo() { 'bar' }; local:foo()", "bar")]
    [Arguments("declare %a:translucent(-10) function local:foo() { 'bar' }; local:foo()", "bar")]
    [Arguments("declare %a:translucent(- (:minus:) 1_000_000) function local:foo() { 'bar' }; local:foo()", "bar")]
    [Arguments("declare %a:target(#a:practice) function local:foo() { 'bar' }; local:foo()", "bar")]
    [Arguments("declare %a:target(#practice) function local:foo() { 'bar' }; local:foo()", "bar")]
    [Arguments("declare %a:target(#Q{}practice) function local:foo() { 'bar' }; local:foo()", "bar")]
    [Arguments("declare %a:target() function local:foo() { 'bar' }; local:foo()", "bar")]
    [Arguments("declare %a:translucent(true()) variable $v := 23; string($v)", "23")]
    [Arguments(
        "string((%Q{http://example.com/speed}fast() %Q{http://example.com/origin}author('Mike') function($x) { $x })(2))",
        "2"
    )]
    [Arguments("string((%Q{_}_('', 1, -2, -3.4, -5.6e7, true(), false()) fn { . })(1))", "1")]
    [Arguments("string((% Q{http://example.com/speed}speed (-1) function($x, $y) { $x + $y })(2, 2))", "4")]
    public async Task AnnotationLiterals_UnderVersion40_AreAccepted(string body, string value) =>
        await Assert
            .That(RunAt($"declare namespace a = 'http://www.example.org/annotation'; {body}", XQueryVersion.V40))
            .IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("count(function-annotations(%a:x('y') fn { . }))", "1")]
    [Arguments("count(function-annotations(%a:x('y') %a:z fn { . }))", "2")]
    [Arguments("function-annotations(%a:x('y') fn { . }) ! map:items(.)", "y")]
    [Arguments("function-annotations(%a:x('y') fn { . }) ! map:keys(.) ! local-name-from-QName(.)", "x")]
    [Arguments("count(function-annotations(fn { . }))", "0")]
    public async Task FocusFunction_UnderVersion40_KeepsItsAnnotations(string body, string value) =>
        await Assert
            .That(RunAt($"declare namespace a = 'http://www.example.org/annotation'; {body}", XQueryVersion.V40))
            .IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("declare %a:translucent(true()) function local:foo() { 'bar' }; local:foo()", XQueryVersion.V31)]
    [Arguments("declare %a:target(#a:practice) function local:foo() { 'bar' }; local:foo()", XQueryVersion.V31)]
    [Arguments("declare %a:translucent(-10) function local:foo() { 'bar' }; local:foo()", XQueryVersion.V31)]
    [Arguments("declare %a:target() function local:foo() { 'bar' }; local:foo()", XQueryVersion.V30)]
    [Arguments("string((%Q{_}_(true()) fn { . })(1))", XQueryVersion.V31)]
    public async Task AnnotationLiterals_UnderLowerVersions_KeepTheSyntaxError(string body, XQueryVersion version) =>
        await Assert
            .That(RunAt($"declare namespace a = 'http://www.example.org/annotation'; {body}", version).Code)
            .IsEqualTo("XPST0003");

    [Test]
    [Arguments(
        "declare %private function local:inc($c) { $c + 1 }; function-annotations(local:inc#1) ! map:keys(.) ! local-name-from-QName(.)",
        "private"
    )]
    [Arguments(
        "declare %private function local:inc($c) { $c + 1 }; string(function-annotations(local:inc#1) ! map:keys(.) ! namespace-uri-from-QName(.))",
        Xq
    )]
    [Arguments("function-annotations(count#1) => count() => string()", "0")]
    [Arguments("function-annotations(fn() { 1 }) => count() => string()", "0")]
    [Arguments("declare function local:f() { 1 }; function-annotations(local:f#0) => count() => string()", "0")]
    [Arguments(
        "let $f := %local:deprecated('0.1', '0.2') fn() {} return string-join(function-annotations($f)?*, ' ')",
        "0.1 0.2"
    )]
    [Arguments(
        "let $f := %Q{uri}name('a', 'b') function($a, $b) {} return string-join(function-annotations($f(?, 5))?*, ' ')",
        "a b"
    )]
    [Arguments(
        "let $f := %Q{http://local/}color('red') %Q{http://local/}color('green') function($c, $d) { $c + $d } return string-join(function-annotations($f(?, 1)) ! (?*), ' ')",
        "red green"
    )]
    [Arguments(
        "declare %private %local:optimized(true()) %local:optimized(false()) function local:inc($c) { $c + 1 }; function-annotations(local:inc#1) => count() => string()",
        "3"
    )]
    [Arguments(
        "declare %private %local:charm(#local:absent) function local:inc($c) { $c + 1 }; string(function-annotations(local:inc#1) => map:merge() => (fn($m) { $m(QName('"
            + Local
            + "', 'charm')) }) ())",
        "local:absent"
    )]
    [Arguments(
        "declare %private() %local:x() function local:inc($c) { $c + 1 }; string(function-annotations(local:inc#1) => map:merge() => map:size())",
        "2"
    )]
    [Arguments(
        "declare %private() %local:x() function local:inc($c) { $c + 1 }; string(count(function-annotations(local:inc#1) => map:merge() => map:get(QName('"
            + Local
            + "', 'x'))))",
        "0"
    )]
    [Arguments(
        "let $a := %local:x fn() { 1 } let $b := %local:x() fn() { 1 } return string(deep-equal(function-annotations($a), function-annotations($b)))",
        "true"
    )]
    [Arguments(
        "(%local:x fn() { 1 }, %local:y fn() { 1 }) ! map:keys(function-annotations(.)) ! local-name-from-QName(.)",
        "x y"
    )]
    public async Task FunctionAnnotations_UnderVersion40_ReturnTheAnnotationsOfTheFunction(
        string query,
        string value
    ) => await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("declare %private function local:f() { 1 }; string(local:f#0 instance of %public fn(*))", "false")]
    [Arguments("declare %private function local:f() { 1 }; string(local:f#0 instance of %private fn(*))", "true")]
    [Arguments(
        "declare %public function local:f() { 1 }; string(local:f#0 instance of %public %private fn(*))",
        "false"
    )]
    [Arguments("declare function local:f() { 1 }; string(local:f#0 instance of %public() fn(*))", "true")]
    [Arguments("declare %private function local:f() { 1 }; string(local:f#0 instance of %private() fn(*))", "true")]
    [Arguments(
        "string-join((count#1, fn() { 1 }) ! (. instance of %public fn(*), . instance of %private fn(*)) ! string(), ' ')",
        "true false true false"
    )]
    [Arguments(
        "string-join(({}, []) ! (. instance of %public fn(*), . instance of %private fn(*)) ! string(), ' ')",
        "true false true false"
    )]
    [Arguments("string(() instance of %eg:x(true()) function(*))", "false")]
    [Arguments("string(() instance of %eg:x(-1, -2, -3, -4) function(*))", "false")]
    [Arguments("string((%eg:x(1) fn() { 1 }) instance of %eg:x(1) fn(*))", "true")]
    [Arguments("string((%eg:x(1) fn() { 1 }) instance of %eg:x(2) fn(*))", "false")]
    [Arguments("string((%eg:x(1) fn() { 1 }) instance of %eg:x fn(*))", "false")]
    [Arguments("string((%eg:x('a', true()) fn() { 1 }) instance of %eg:x('a', true()) fn() as item()*)", "true")]
    public async Task FunctionTest_WithAnnotationAssertions_UnderVersion40_MatchesTheAnnotations(
        string query,
        string value
    ) =>
        await Assert
            .That(RunAt($"declare namespace eg = 'http://example.com'; {query}", XQueryVersion.V40))
            .IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("let $f as %private fn(*) := count#1 return $f(1)")]
    [Arguments("declare function local:apply($f as %private fn() as item()*) { $f() }; local:apply(fn() { 1 })")]
    public async Task FunctionTest_WithAnAssertionThatTheFunctionLacks_IsXPTY0004(string query) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo("XPTY0004");

    [Test]
    public async Task FunctionTest_WithAnnotationAssertions_UnderVersion31_KeepsTheSyntaxError() =>
        await Assert
            .That(RunAt("string(count#1 instance of %private fn(*))", XQueryVersion.V31).Code)
            .IsEqualTo("XPST0003");

    [Test]
    public async Task FunctionAnnotations_UnderVersion31_IsNotDefined() =>
        await Assert
            .That(
                RunAt(
                    "declare %private function local:f() { 1 }; function-annotations(local:f#0)",
                    XQueryVersion.V31
                ).Code
            )
            .IsEqualTo("XPST0017");
}
