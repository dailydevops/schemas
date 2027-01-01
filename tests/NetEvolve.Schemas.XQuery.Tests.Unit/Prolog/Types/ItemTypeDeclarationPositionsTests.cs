namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Types;

using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Types.TypeFixture;

/// <summary>The positions of a query that take a declared item type besides a sequence type: cast, map keys, grouping variables, and constructor functions.</summary>
public class ItemTypeDeclarationPositionsTests
{
    private const string Union = "declare type local:int-or-string as (xs:integer | xs:string); ";

    [Test]
    [Arguments(Union + "'fred' cast as local:int-or-string", "fred")]
    [Arguments(Union + "'fred' cast as local:int-or-string instance of xs:string", "true")]
    [Arguments(Union + "'30' cast as local:int-or-string instance of xs:integer", "true")]
    [Arguments(Union + "'30' cast as local:int-or-string", "30")]
    [Arguments(Union + "'fred' castable as local:int-or-string", "true")]
    [Arguments(Union + "() castable as local:int-or-string?", "true")]
    [Arguments(Union + "() castable as local:int-or-string", "false")]
    [Arguments(Union + "(1, 2) castable as local:int-or-string", "false")]
    [Arguments("declare %public type local:t as (xs:integer | xs:string); 'fred' castable as local:t", "true")]
    [Arguments("declare %private type local:t as (xs:integer | xs:string); 'fred' castable as local:t", "true")]
    [Arguments("declare type local:n as xs:integer; '5' cast as local:n instance of xs:integer", "true")]
    [Arguments("declare type local:n as xs:integer; 'x' castable as local:n", "false")]
    [Arguments("declare type local:a as xs:integer; declare type local:b as local:a; '7' cast as local:b + 1", "8")]
    [Arguments("declare type local:e as enum('a', 'b'); 'a' cast as local:e", "a")]
    [Arguments("declare type local:e as enum('a', 'b'); 'c' castable as local:e", "false")]
    [Arguments(
        "declare type local:u as (local:i | xs:string); declare type local:i as xs:integer; '9' cast as local:u instance of xs:integer",
        "true"
    )]
    [Arguments("declare type local:num as xs:numeric; '1.5' cast as local:num instance of xs:double", "true")]
    [Arguments(
        "declare function local:f() { '2026-06-30' cast as local:x-type }; declare type local:x-type as (xs:date | xs:time); local:f() instance of xs:date",
        "true"
    )]
    public async Task CastAndCastable_WithADeclaredName_UseTheDefinition(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(Union + "(1, 2) cast as local:int-or-string", "XPTY0004")]
    [Arguments("declare type local:t as (xs:integer | xs:date); xs:QName('a') cast as local:t", "XPTY0004")]
    [Arguments("declare type local:t as (xs:integer | xs:date); 'x' cast as local:t", "FORG0001")]
    [Arguments("declare type local:n as xs:integer; 'x' cast as local:n", "FORG0001")]
    public async Task Cast_WithADeclaredName_ReportsTheErrorOfTheCast(string query, string code) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("declare type local:k as element(*); declare variable $m as map(local:k, item()*) := {}; 1")]
    [Arguments("declare type local:k as record(a as xs:string); declare variable $m as map(local:k, item()*) := {}; 1")]
    [Arguments(
        "declare type local:k as (xs:string | element(*)); declare variable $m as map(local:k, item()*) := {}; 1"
    )]
    [Arguments(
        "declare type local:j as element(*); declare type local:k as local:j; 1 instance of map(local:k, item()*)"
    )]
    [Arguments("declare record local:r (a as xs:string); declare variable $m as map(local:r, item()*) := {}; 1")]
    public async Task MapKeyType_ThatNamesATypeThatIsNoGeneralizedAtomicType_IsXPST0152(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPST0152"));

    [Test]
    [Arguments(
        "declare type local:k as xs:string; declare variable $m as map(local:k, item()*) := {'a': 1}; $m?a",
        "1"
    )]
    [Arguments(
        "declare type local:k as (xs:string | xs:integer); {'a': 1, 2: 3} instance of map(local:k, xs:integer)",
        "true"
    )]
    [Arguments("declare type local:k as enum('a', 'b'); {'a': 1} instance of map(local:k, xs:integer)", "true")]
    [Arguments(
        "declare type local:j as xs:string; declare type local:k as local:j; {'a': 1} instance of map(local:k, xs:integer)",
        "true"
    )]
    [Arguments("{'a': 1} instance of map((xs:numeric | xs:string), xs:integer)", "true")]
    [Arguments("{'a': 1} instance of map(element(), item()*)", "false")]
    [Arguments("{} instance of map(function(*), item()*)", "true")]
    [Arguments("declare type local:m as map(xs:string, item()*); {'a': 1} instance of local:m", "true")]
    public async Task MapKeyType_ThatIsWrittenInFullOrNamesAnAtomicType_IsAccepted(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "declare function local:f() { for $x in 1 to 1000 group by $g as local:group-type+ := $x mod 50 return count($x) }; declare type local:group-type as xs:long; local:f() => distinct-values()",
        "20"
    )]
    [Arguments("for $x in 1 to 4 group by $g as xs:long := $x mod 2 return $g instance of xs:long", "true true")]
    [Arguments(
        "declare type local:t as xs:double; for $x in 1 to 3 group by $g as local:t := $x mod 2 return $g instance of xs:double",
        "true true"
    )]
    [Arguments("for $x in 1 to 4 group by $g as xs:integer := $x mod 2 return $g instance of xs:integer", "true true")]
    public async Task GroupBy_WithADeclaredType_CoercesTheKey(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $x in 1 to 4 group by $g as xs:string := $x mod 2 return $g")]
    [Arguments("for $x in 1 to 4 group by $g as xs:long := ($x, $x) return $g")]
    [Arguments("for $x in 1 to 4 group by $g as xs:byte := $x * 1000 return $g")]
    public async Task GroupBy_WithAKeyThatDoesNotCoerce_IsAnXPTY0004(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments("declare type local:num as xs:numeric; local:num('1.5') instance of xs:double", "true")]
    [Arguments("declare type local:num as xs:numeric; local:num(3) instance of xs:integer", "true")]
    [Arguments("declare type local:num as xs:numeric; local:num(<a>2.5</a>) instance of xs:double", "true")]
    public async Task Constructor_OfTheNumericUnion_TriesTheDoubleFirst(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare type local:foo as xs:integer; declare function local:foo() { 42 }; 1")]
    [Arguments("declare function local:foo() { 42 }; declare type local:foo as xs:integer; 1")]
    [Arguments("declare type local:foo as xs:integer; declare function local:foo($a) { $a }; 1")]
    [Arguments("declare type local:foo as (xs:integer | xs:string); declare function local:foo() { 42 }; 1")]
    public async Task Constructor_OverlappingAUserFunction_IsXQST0034(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XQST0034"));

    [Test]
    [Arguments("declare type local:foo as xs:integer; declare function local:foo($a, $b) { $a }; local:foo(1, 2)", "1")]
    [Arguments("declare record local:foo (a as xs:integer); declare function local:bar() { 42 }; local:bar()", "42")]
    public async Task Constructor_NextToAUserFunctionOfAnotherArity_IsAccepted(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "declare type local:qname as xs:QName; <x xmlns:p=\"urn:p\">{ namespace-uri-from-QName(local:qname('p:c')) }</x>/string()",
        "urn:p"
    )]
    [Arguments(
        "declare namespace p = 'urn:a'; declare type local:qname as xs:QName; <x xmlns:p=\"urn:b\">{ namespace-uri-from-QName(local:qname('p:c')) }</x>/string()",
        "urn:b"
    )]
    [Arguments(
        "declare namespace p = 'urn:a'; declare type local:qname as xs:QName; string(namespace-uri-from-QName(local:qname('p:c')))",
        "urn:a"
    )]
    [Arguments(
        "declare type local:qname as xs:QName; <x xmlns=\"urn:e\">{ namespace-uri-from-QName(local:qname('c')) }</x>/string()",
        "urn:e"
    )]
    [Arguments(
        "declare type local:qname as xs:QName; <x xmlns:p=\"urn:p\">{ namespace-uri-from-QName(function-lookup(#local:qname, 1)('p:c')) }</x>/string()",
        "urn:p"
    )]
    [Arguments(
        "declare type local:qname as xs:QName; <x xmlns:p=\"urn:p\">{ namespace-uri-from-QName((local:qname#1)('p:c')) }</x>/string()",
        "urn:p"
    )]
    [Arguments(
        "declare type local:q as (xs:QName | xs:integer); <x xmlns:p=\"urn:p\">{ namespace-uri-from-QName(local:q('p:c')) }</x>/string()",
        "urn:p"
    )]
    public async Task Constructor_OfANamespaceSensitiveType_ResolvesPrefixesWhereItIsCalled(
        string query,
        string expected
    ) => await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Constructor_OfANamespaceSensitiveType_DoesNotSeeThePrefixesOfAnotherPlace() =>
        await Assert
            .That(Run40("declare type local:qname as xs:QName; local:qname('p:c')"))
            .IsEqualTo((string.Empty, "FONS0004"));

    [Test]
    public async Task PrivateTypes_OfALibrary_ResolveInsideTheLibraryWhenTheImporterDeclaresTheSameNames()
    {
        const string Lib = "http://example.ns/module4";
        var library = Library(
            "lib",
            Lib,
            "declare %public type lib:dateTimeSupplier as fn() as record(date as lib:dateSupplier, time as lib:timeSupplier); "
                + "declare %private type lib:dateSupplier as fn() as xs:date; "
                + "declare %private type lib:timeSupplier as fn() as xs:time; "
                + "declare %public variable $lib:dateTimeNow as lib:dateTimeSupplier := fn() { { 'date': current-date#0, 'time': current-time#0 } };"
        );
        var query =
            $"{Import("mod4", Lib)} "
            + "declare %private type mod4:dateSupplier as element(foo); declare %private type mod4:timeSupplier as element(bar); "
            + "let $provider as mod4:dateTimeSupplier := $mod4:dateTimeNow "
            + "let $dt := $provider() "
            + "return ($dt?date() instance of xs:date, $dt?time() instance of xs:time)";

        await Assert.That(Run40(query, (Lib, library))).IsEqualTo(("true true", string.Empty));
    }

    [Test]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task NamedTypes_BelowLevel40_StayASyntaxError(XQueryVersion level) =>
        await Assert
            .That(RunAt("declare type local:t as (xs:integer | xs:string); 'a' cast as local:t", level))
            .IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    [Arguments("declare variable $v as fn() as record(a as xs:integer) := fn() { { 'a': 1 } }; $v()?a", "1")]
    [Arguments("declare variable $v as xs:double := 1; $v instance of xs:double", "true")]
    [Arguments("declare variable $v as xs:long := 5; $v instance of xs:long", "true")]
    [Arguments(
        "declare type local:t as xs:double; declare variable $v as local:t := 1; $v instance of xs:double",
        "true"
    )]
    public async Task GlobalVariable_WithADeclaredType_IsCoercedUnderLevel40(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare variable $v as xs:double := 1; $v", XQueryVersion.V31)]
    [Arguments("declare variable $v as xs:double := 1; $v", XQueryVersion.V30)]
    public async Task GlobalVariable_WithADeclaredType_MustMatchBeforeLevel40(string query, XQueryVersion level) =>
        await Assert.That(RunAt(query, level)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments("declare variable $v as xs:string := 1; $v")]
    [Arguments("declare variable $v as xs:integer := 'a'; $v")]
    [Arguments("declare variable $v as xs:byte := 1000; $v")]
    public async Task GlobalVariable_ThatDoesNotCoerce_IsAnXPTY0004(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments(
        "declare type local:q as (xs:QName | xs:integer); <x xmlns:p=\"urn:p\">{ string(namespace-uri-from-QName('p:c' cast as local:q)) }</x>/string()",
        "urn:p"
    )]
    [Arguments(
        "declare namespace p = 'urn:a'; declare type local:q as (xs:QName | xs:integer); <x xmlns:p=\"urn:b\">{ string(namespace-uri-from-QName('p:c' cast as local:q)) }</x>/string()",
        "urn:b"
    )]
    [Arguments(
        "declare type local:q as (xs:QName | xs:integer); <x xmlns:p=\"urn:p\">{ 'p:c' castable as local:q }</x>/string()",
        "true"
    )]
    [Arguments("declare type local:q as (xs:QName | xs:integer); 'p:c' castable as local:q", "false")]
    public async Task Cast_ToADeclaredNamespaceSensitiveType_ResolvesPrefixesWhereItIsWritten(
        string query,
        string expected
    ) => await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare type local:foo as xs:integer; <a>5</a> ! local:foo()", "5")]
    [Arguments("declare type local:foo as xs:integer; 7 ! local:foo#0()", "7")]
    [Arguments("declare type local:foo as xs:integer; <a>5</a> ! function-lookup(#local:foo, 0)()", "5")]
    [Arguments("declare type local:foo as xs:integer; count(() ! local:foo())", "0")]
    public async Task Constructor_WithoutAnArgument_TakesTheContextValue(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Constructor_WithoutAnArgument_NeedsAContextValue() =>
        await Assert
            .That(Run40("declare type local:foo as xs:integer; local:foo()"))
            .IsEqualTo((string.Empty, "XPDY0002"));

    [Test]
    [Arguments("declare type local:n as xs:integer; (1, 2) ! (. treat as local:n)", "1 2")]
    [Arguments("declare type local:n as xs:integer; typeswitch (1) case local:n return 'n' default return 'd'", "n")]
    [Arguments("declare type local:n as xs:integer; for $i as local:n in (3, 1, 2) order by $i return $i", "1 2 3")]
    [Arguments("declare type local:n as xs:integer; let $i as local:n := 3 return $i", "3")]
    [Arguments(
        "declare type local:n as xs:integer; for tumbling window $w as local:n* in (1, 2, 3) start when true() return count($w)",
        "1 1 1"
    )]
    [Arguments("declare type local:n as xs:integer; (function($a as local:n) as local:n { $a + 1 })(1)", "2")]
    [Arguments(
        "declare type local:n as xs:integer; declare function local:f($a as local:n) as local:n { $a * 2 }; local:f(4)",
        "8"
    )]
    [Arguments("declare type local:n as xs:integer; declare record local:r (a as local:n); local:r(a := 1)?a", "1")]
    [Arguments("declare type local:n as xs:integer; {'a': 1} instance of record(a as local:n)", "true")]
    [Arguments("declare type local:n as xs:integer; [1, 2] instance of array(local:n)", "true")]
    [Arguments(
        "declare type local:n as xs:integer; function() as local:n { 1 } instance of function() as local:n",
        "true"
    )]
    [Arguments("declare type local:n as xs:integer; declare variable $v as local:n+ := (1, 2); sum($v)", "3")]
    public async Task DeclaredType_InEveryPositionOfASequenceType_IsResolved(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare type local:n as xs:integer; 'a' treat as local:n", "XPDY0050")]
    [Arguments(
        "declare type local:n as xs:integer; declare function local:f($a as local:n) { $a }; local:f('a')",
        "XPTY0004"
    )]
    [Arguments("declare type local:n as xs:integer; let $i as local:n := 'a' return $i", "XPTY0004")]
    public async Task DeclaredType_ThatTheValueDoesNotMatch_RaisesTheError(string query, string code) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, code));
}
