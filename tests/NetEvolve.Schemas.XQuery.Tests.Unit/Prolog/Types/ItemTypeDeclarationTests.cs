namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Types;

using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Types.TypeFixture;

/// <summary>The item type declaration <c>declare type</c> (XQuery 4.0 draft, "Item Type Declarations") with synthetic queries.</summary>
public class ItemTypeDeclarationTests
{
    [Test]
    [Arguments("declare type local:t as (xs:integer | xs:string); 2 instance of local:t", "true")]
    [Arguments("declare type local:t as (xs:integer | xs:string); (2, 'a') instance of local:t*", "true")]
    [Arguments("declare type local:t as (xs:integer | xs:string); 2.5 instance of local:t", "false")]
    [Arguments("declare type local:t as (xs:integer | xs:string); () instance of local:t?", "true")]
    [Arguments("declare type local:t as (xs:integer | xs:string); () instance of local:t", "false")]
    [Arguments("declare type local:m as map(xs:string, xs:integer); map{'a': 1} instance of local:m", "true")]
    [Arguments("declare type local:m as map(xs:string, xs:integer); map{'a': 'b'} instance of local:m", "false")]
    [Arguments("declare type local:a as array(xs:integer); [1, 2] instance of local:a", "true")]
    [Arguments("declare type local:a as array(xs:integer); ['x'] instance of local:a", "false")]
    [Arguments(
        "declare type local:f as fn(xs:integer) as xs:integer; fn($x as xs:integer) as xs:integer { $x } instance of local:f",
        "true"
    )]
    [Arguments(
        "declare type local:f as fn(xs:integer) as xs:integer; fn($x as xs:string) as xs:string { $x } instance of local:f",
        "false"
    )]
    [Arguments(
        "declare type local:r as record(a as xs:integer, b as xs:string); map{'a': 1, 'b': 'x'} instance of local:r",
        "true"
    )]
    [Arguments(
        "declare type local:r as record(a as xs:integer, b as xs:string); map{'a': 'z', 'b': 'x'} instance of local:r",
        "false"
    )]
    [Arguments("declare type local:c as enum('red', 'green'); 'red' instance of local:c", "true")]
    [Arguments("declare type local:c as enum('red', 'green'); 'blue' instance of local:c", "false")]
    [Arguments("declare type local:n as xs:integer; 1 instance of local:n", "true")]
    [Arguments("declare type local:n as xs:integer; 'a' instance of local:n", "false")]
    public async Task InstanceOf_WithADeclaredName_MatchesTheDefinition(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare type local:n as xs:integer; local:n('42') + 1", "43")]
    [Arguments("declare type local:n as xs:integer; local:n(4.0) instance of xs:integer", "true")]
    [Arguments("declare type local:n as xs:integer; count(local:n(()))", "0")]
    [Arguments("declare type local:c as enum('red', 'green'); local:c('red')", "red")]
    [Arguments("declare type local:t as (xs:integer | xs:boolean); local:t('7') instance of xs:integer", "true")]
    [Arguments("declare type local:t as (xs:integer | xs:boolean); local:t('true') instance of xs:boolean", "true")]
    [Arguments("declare type local:a as xs:integer; declare type local:b as local:a; local:b('5') + 1", "6")]
    [Arguments("declare type local:n as xs:integer; local:n(('1')) instance of local:n", "true")]
    public async Task Constructor_OfAGeneralizedAtomicType_CastsTheArgument(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    // XPath 4.0 follows XSD 1.1, so the constructor function selects the same casting table as the cast (#3616).
    [Test]
    [Arguments("declare type local:t as (xs:double | xs:boolean); local:t('+INF') gt 1e300", "true")]
    [Arguments("declare type local:t as (xs:float | xs:boolean); local:t('+INF') gt 1e300", "true")]
    [Arguments("declare type local:t as xs:double; local:t('+INF') gt 1e300", "true")]
    [Arguments(
        "declare type local:t as (xs:anyURI | xs:boolean); local:t(codepoints-to-string(1)) instance of xs:anyURI",
        "true"
    )]
    public async Task Constructor_OfAGeneralizedAtomicType_UsesTheTableOfTheCast(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare type local:n as xs:integer; local:n('x')", "FORG0001")]
    [Arguments("declare type local:c as enum('red', 'green'); local:c('blue')", "FORG0001")]
    [Arguments("declare type local:n as xs:integer; local:n(1, 2)", "XPST0017")]
    [Arguments("declare type local:n as xs:integer; local:n((1, 2))", "XPTY0004")]
    public async Task Constructor_OfAGeneralizedAtomicType_ReportsTheErrorOfTheCast(string query, string code) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("declare type local:m as map(xs:string, xs:integer); local:m(map{})")]
    [Arguments("declare type local:r as record(a as xs:integer); local:r(map{'a': 1})")]
    [Arguments("declare type local:t as (xs:integer | map(*)); local:t(1)")]
    [Arguments("declare record local:r(a as xs:integer); declare type local:t as (xs:integer | local:r); local:t(1)")]
    [Arguments("declare record local:r(a as xs:integer); declare type local:t as (local:r); local:t(1)")]
    [Arguments("declare type local:t as (item()); local:t(1)")]
    [Arguments("declare type local:n as xs:integer; local:n(1, 2)")]
    [Arguments("declare type local:n as xs:integer; declare function local:n($x) { 1 }; 1")]
    public async Task Constructor_OfAnotherItemType_IsNotDeclared(string query) =>
        await Assert.That(Run40(query).Code).IsNotEqualTo(string.Empty);

    [Test]
    public async Task InstanceOf_WithAnUnprefixedNameInNoNamespace_MatchesTheDefinition() =>
        await Assert
            .That(Run40("declare type color as enum('red', 'green'); 'red' instance of color"))
            .IsEqualTo(("true", string.Empty));

    [Test]
    public async Task InstanceOf_WithAnUnprefixedNameUnderTheDefaultTypeNamespace_UsesThatNamespace() =>
        await Assert
            .That(
                Run40(
                    "declare default element namespace 'urn:types'; declare type color as enum('red'); 'red' instance of color"
                )
            )
            .IsEqualTo(("true", string.Empty));

    [Test]
    [Arguments("declare type local:t as (xs:integer | xs:string); 'a' treat as local:t", "a")]
    [Arguments("declare type local:t as (xs:integer | xs:string); (1, 2) treat as local:t+", "1 2")]
    public async Task TreatAs_WithADeclaredName_ReturnsTheValue(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task TreatAs_WithAValueOfAnotherType_RaisesAnError()
    {
        var (value, code) = Run40("declare type local:t as (xs:integer | xs:string); 1.5 treat as local:t");

        await Assert.That(value).IsEqualTo(string.Empty);
        await Assert.That(code).IsNotEqualTo(string.Empty);
    }

    [Test]
    [Arguments("declare type local:n as xs:integer; '5' cast as local:n", "5")]
    [Arguments("declare type local:n as xs:integer; ('5' cast as local:n) + 1", "6")]
    [Arguments("declare type local:n as xs:integer; '5' castable as local:n", "true")]
    [Arguments("declare type local:n as xs:integer; 'x' castable as local:n", "false")]
    [Arguments("declare type local:n as xs:integer; declare type local:m as local:n; '7' cast as local:m", "7")]
    public async Task CastAs_WithADeclaredAtomicName_CastsToTheDefinition(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare type local:e as enum('a'); 'a' cast as local:e", "a")]
    [Arguments("declare type local:e as enum('a', 'b'); 'b' castable as local:e", "true")]
    [Arguments("declare type local:e as enum('a', 'b'); 'c' castable as local:e", "false")]
    [Arguments("declare type local:e as enum('a'); declare type local:f as local:e; 'a' cast as local:f", "a")]
    public async Task CastAs_WithADeclaredEnumeration_CastsAMemberValue(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task CastAs_WithADeclaredEnumeration_RaisesFORG0001ForAValueOutsideIt() =>
        await Assert
            .That(Run40("declare type local:e as enum('a'); 'b' cast as local:e"))
            .IsEqualTo((string.Empty, "FORG0001"));

    [Test]
    [Arguments(
        "declare type local:t as (xs:integer | xs:string); declare function local:f($x as local:t) as local:t { $x }; local:f(3)",
        "3"
    )]
    [Arguments(
        "declare type local:t as (xs:integer | xs:string); declare function local:f($x as local:t*) as xs:integer { count($x) }; local:f((1, 'a'))",
        "2"
    )]
    [Arguments(
        "declare type local:t as (xs:integer | xs:string); declare variable $v as local:t* := (1, 'a'); count($v)",
        "2"
    )]
    [Arguments("declare type local:t as xs:integer; let $f := fn($x as local:t) { $x + 1 } return $f(1)", "2")]
    [Arguments("declare type local:t as xs:integer; for $i as local:t in (1, 2) return $i", "1 2")]
    public async Task SignaturesAndVariables_WithADeclaredName_AreCheckedAgainstTheDefinition(
        string query,
        string expected
    ) => await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "declare type local:t as (xs:integer | xs:string); declare function local:f($x as local:t) { $x }; local:f(1.5)"
    )]
    [Arguments(
        "declare type local:t as (xs:integer | xs:string); declare function local:f() as local:t { 1.5 }; local:f()"
    )]
    [Arguments("declare type local:t as xs:integer; declare variable $v as local:t := 'a'; $v")]
    public async Task SignaturesAndVariables_WithAValueOfAnotherType_RaiseAnXPTY0004(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments(
        "declare variable $x as local:b := 1; declare type local:b as local:a; declare type local:a as xs:integer; $x instance of local:b",
        "true"
    )]
    [Arguments(
        "declare type local:list as array(local:item); declare type local:item as xs:integer; [1] instance of local:list",
        "true"
    )]
    [Arguments(
        "declare type local:list as array(local:item); declare type local:item as xs:integer; ['a'] instance of local:list",
        "false"
    )]
    [Arguments(
        "declare type local:x as (local:a | local:b); declare type local:a as xs:integer; declare type local:b as xs:string; 'z' instance of local:x",
        "true"
    )]
    public async Task ForwardReferencesAndNestedNames_ResolveThroughTheTable(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare type local:a as local:b; declare type local:b as local:a; 1")]
    [Arguments("declare type local:a as local:a; 1")]
    [Arguments("declare type local:a as array(local:a); 1")]
    [Arguments(
        "declare type local:yin as map(xs:string, local:yan); declare type local:yan as map(xs:string, local:yin); 1"
    )]
    [Arguments("declare type local:list as array(local:item); declare type local:item as (xs:double | local:list); 1")]
    [Arguments("declare type local:a as fn(local:b) as xs:integer; declare type local:b as (xs:string | local:a); 1")]
    [Arguments("declare type local:a as record(x as local:a?); 1")]
    public async Task Declaration_WithACycleThroughDeclaredTypes_IsAnXQST0140(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XQST0140"));

    [Test]
    [Arguments("declare type local:a as xs:integer; declare type local:a as xs:string; 1")]
    [Arguments("declare type local:a as xs:integer; declare %private type local:a as xs:integer; 1")]
    public async Task Declaration_OfAnExistingName_IsAnXQST0146(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XQST0146"));

    [Test]
    [Arguments("declare type xs:foo as xs:integer; 1")]
    [Arguments("declare type fn:foo as xs:integer; 1")]
    [Arguments("declare type xs:integer as xs:string; 1")]
    public async Task Declaration_InAReservedNamespace_IsAnXQST0045(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XQST0045"));

    [Test]
    [Arguments("declare %private %public type local:a as xs:integer; 1")]
    [Arguments("declare %public %public type local:a as xs:integer; 1")]
    [Arguments("declare %private %private type local:a as xs:integer; 1")]
    public async Task Declaration_WithTwoVisibilityAnnotations_IsAnXQST0106(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XQST0106"));

    [Test]
    [Arguments("declare %public type local:a as xs:integer; 1 instance of local:a", "true")]
    [Arguments("declare %private type local:a as xs:integer; 1 instance of local:a", "true")]
    public async Task Declaration_WithAVisibilityAnnotationInAMainModule_IsNotAnError(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Declaration_WithAnUnknownTypeInTheDefinition_IsAnXPST0051() =>
        await Assert.That(Run40("declare type local:a as local:nothing; 1")).IsEqualTo((string.Empty, "XPST0051"));

    [Test]
    public async Task Declaration_WithAnUnboundPrefix_IsAnXPST0081() =>
        await Assert.That(Run40("declare type nope:a as xs:integer; 1")).IsEqualTo((string.Empty, "XPST0081"));

    [Test]
    [Arguments(XQueryVersion.V10)]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Declaration_BelowLevel40_IsASyntaxError(XQueryVersion level) =>
        await Assert.That(RunAt("declare type local:a as xs:integer; 1", level).Code).IsEqualTo("XPST0003");

    [Test]
    public async Task Table_IsNotSharedBetweenQueries()
    {
        var first = Run40("declare type local:a as xs:integer; 1 instance of local:a");
        var second = Run40("1 instance of local:a");

        await Assert.That(first).IsEqualTo(("true", string.Empty));
        await Assert.That(second).IsEqualTo((string.Empty, "XPST0051"));
    }

    [Test]
    public async Task PublicType_OfAnImportedModule_IsUsableInEveryTypePosition()
    {
        var lib = Library(
            "a",
            LibA,
            "declare type a:int-or-string as (xs:integer | xs:string); declare type a:n as xs:integer;"
        );
        var prolog = Import("a", LibA);

        await Assert
            .That(Run40($"{prolog} 2 instance of a:int-or-string", (LibA, lib)))
            .IsEqualTo(("true", string.Empty));
        await Assert.That(Run40($"{prolog} 'x' treat as a:int-or-string", (LibA, lib))).IsEqualTo(("x", string.Empty));
        await Assert.That(Run40($"{prolog} '5' cast as a:n", (LibA, lib))).IsEqualTo(("5", string.Empty));
        await Assert
            .That(Run40($"{prolog} declare variable $v as a:n* := (1, 2); count($v)", (LibA, lib)))
            .IsEqualTo(("2", string.Empty));
        await Assert
            .That(
                Run40(
                    $"{prolog} declare function local:f($x as a:int-or-string) as a:n {{ 1 }}; local:f('s')",
                    (LibA, lib)
                )
            )
            .IsEqualTo(("1", string.Empty));
        await Assert
            .That(
                Run40(
                    $"{prolog} declare function local:f($x as a:int-or-string) as a:n {{ 1 }}; local:f(1.5)",
                    (LibA, lib)
                ).Code
            )
            .IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task PrivateType_OfAnImportedModule_IsNotVisibleToTheImporter()
    {
        var lib = Library(
            "a",
            LibA,
            "declare %private type a:hidden as xs:integer; declare type a:shown as xs:integer;"
        );
        var prolog = Import("a", LibA);

        await Assert.That(Run40($"{prolog} 1 instance of a:shown", (LibA, lib))).IsEqualTo(("true", string.Empty));
        await Assert.That(Run40($"{prolog} 1 instance of a:hidden", (LibA, lib))).IsEqualTo((string.Empty, "XPST0051"));
    }

    [Test]
    public async Task PublicFunction_WithAPrivateTypeInItsSignature_StaysCallable()
    {
        var lib = Library(
            "a",
            LibA,
            "declare %private type a:hidden as xs:integer; declare function a:f($x as a:hidden) as a:hidden { $x + 1 };"
        );

        await Assert.That(Run40($"{Import("a", LibA)} a:f(1)", (LibA, lib))).IsEqualTo(("2", string.Empty));
        await Assert.That(Run40($"{Import("a", LibA)} a:f('no')", (LibA, lib)).Code).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task PublicType_MayNameAPrivateType_OfItsOwnModule()
    {
        var lib = Library(
            "a",
            LibA,
            "declare %private type a:hidden as xs:integer; declare type a:shown as array(a:hidden);"
        );

        await Assert
            .That(Run40($"{Import("a", LibA)} [1, 2] instance of a:shown", (LibA, lib)))
            .IsEqualTo(("true", string.Empty));
    }

    [Test]
    public async Task Library_WithATypeOutsideItsTargetNamespace_IsAnXQST0048()
    {
        var lib = Library("a", LibA, "declare namespace o = 'urn:other'; declare type o:t as xs:integer;");

        await Assert.That(Run40(Import("a", LibA) + " 1", (LibA, lib)).Code).IsEqualTo("XQST0048");
    }

    [Test]
    public async Task Library_WithAPrivateTypeOutsideItsTargetNamespace_IsAccepted()
    {
        var lib = Library(
            "a",
            LibA,
            "declare namespace o = 'urn:other'; declare %private type o:t as xs:integer; declare function a:f() { 1 instance of o:t };"
        );

        await Assert.That(Run40(Import("a", LibA) + " a:f()", (LibA, lib))).IsEqualTo(("true", string.Empty));
    }

    [Test]
    public async Task Import_OfAModuleThatDoesNotImportIt_DoesNotShareTheTable()
    {
        var a = Library("a", LibA, "declare type a:t as xs:integer;");
        var b = Library("b", LibB, "declare function b:f() { 1 instance of a:t };");

        // b does not import a, so a:t is not in scope in b even though the main module imports both.
        var query = $"{Import("a", LibA)} {Import("b", LibB)} b:f()";

        await Assert.That(Run40(query, (LibA, a), (LibB, b)).Code).IsEqualTo("XPST0081");
    }

    [Test]
    public async Task Import_IsNotTransitive()
    {
        var a = Library("a", LibA, "declare type a:t as xs:integer;");
        var b = Library(
            "b",
            LibB,
            $"{Import("a", LibA)} declare type b:u as a:t; declare function b:f() {{ 1 instance of a:t }};"
        );
        var viaB = $"{Import("b", LibB)} declare namespace a = '{LibA}'; 1 instance of a:t";

        await Assert.That(Run40($"{Import("b", LibB)} b:f()", (LibA, a), (LibB, b))).IsEqualTo(("true", string.Empty));
        await Assert
            .That(Run40($"{Import("b", LibB)} 1 instance of b:u", (LibA, a), (LibB, b)))
            .IsEqualTo(("true", string.Empty));
        await Assert.That(Run40(viaB, (LibA, a), (LibB, b)).Code).IsEqualTo("XPST0051");
    }

    [Test]
    public async Task Import_OfTheSameModuleOnTwoPaths_IsNoDuplicate()
    {
        var c = Library("c", LibC, "declare type c:t as xs:integer;");
        var a = Library("a", LibA, $"{Import("c", LibC)} declare function a:f() {{ 1 instance of c:t }};");
        var b = Library("b", LibB, $"{Import("c", LibC)} declare function b:f() {{ 2 instance of c:t }};");
        var query = $"{Import("a", LibA)} {Import("b", LibB)} {Import("c", LibC)} (a:f(), b:f(), 3 instance of c:t)";

        await Assert.That(Run40(query, (LibA, a), (LibB, b), (LibC, c))).IsEqualTo(("true true true", string.Empty));
    }

    [Test]
    public async Task Declaration_OfAnImportedPublicName_IsAnXQST0146()
    {
        var lib = Library("a", LibA, "declare type a:t as xs:integer;");

        await Assert
            .That(Run40($"{Import("a", LibA)} declare type a:t as xs:string; 1", (LibA, lib)).Code)
            .IsEqualTo("XQST0146");
    }

    [Test]
    public async Task Declaration_OfAnImportedPrivateName_IsAccepted()
    {
        var lib = Library("a", LibA, "declare %private type a:t as xs:integer;");

        await Assert
            .That(Run40($"{Import("a", LibA)} declare type a:t as xs:string; 'x' instance of a:t", (LibA, lib)))
            .IsEqualTo(("true", string.Empty));
    }

    [Test]
    public async Task Import_OfModulesThatImportEachOther_ResolvesTheTypesOfBoth()
    {
        var a = Library(
            "a",
            LibA,
            $"{Import("b", LibB)} declare type a:t as xs:integer; declare function a:f() {{ 1 instance of b:u }};"
        );
        var b = Library(
            "b",
            LibB,
            $"{Import("a", LibA)} declare type b:u as xs:integer; declare function b:f() {{ 1 instance of a:t }};"
        );

        await Assert
            .That(Run40($"{Import("a", LibA)} {Import("b", LibB)} (a:f(), b:f())", (LibA, a), (LibB, b)))
            .IsEqualTo(("true true", string.Empty));
    }

    [Test]
    public async Task Cycle_ThroughImportedModules_IsAnXQST0140()
    {
        var a = Library("a", LibA, $"{Import("b", LibB)} declare type a:t as array(b:u);");
        var b = Library("b", LibB, $"{Import("a", LibA)} declare type b:u as array(a:t);");

        await Assert.That(Run40($"{Import("a", LibA)} 1", (LibA, a), (LibB, b)).Code).IsEqualTo("XQST0140");
    }
}
