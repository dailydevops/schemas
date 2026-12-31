namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Types.Records;

using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>The rules of <c>declare record</c> under XQuery 4.0: constructor function items, subtyping, derived records, defaults, constraints, and coercion.</summary>
public class RecordDeclarationRules40Tests
{
    [Test]
    [Arguments(
        "declare record one(x as xs:integer, y as xs:integer); declare record two(x as xs:int, y as xs:int); two#2 instance of fn(xs:int, xs:int) as two",
        "true"
    )]
    [Arguments(
        "declare record one(x as xs:integer, y as xs:integer); declare record two extends one(); two#2 instance of fn(xs:integer, xs:integer) as one",
        "true"
    )]
    [Arguments(
        "declare record one(x as xs:integer, y as xs:integer); declare record two extends one(z as xs:integer); two#3 instance of fn(xs:integer, xs:integer, xs:integer) as one",
        "true"
    )]
    [Arguments(
        "declare record local:info(name as xs:string, size as xs:double); local:info#2 instance of function(xs:string, xs:double) as local:info",
        "true"
    )]
    [Arguments(
        "declare record local:info(name as xs:string, size as xs:double); local:info#2 instance of function(xs:integer, xs:double) as local:info",
        "false"
    )]
    [Arguments(
        "declare record local:info(name as xs:string, size as xs:double); local:info#2 instance of function(xs:string, xs:double) as map(*)",
        "true"
    )]
    [Arguments(
        "declare record local:info(name as xs:string, size as xs:double); local:info#2 instance of function(xs:string, xs:double) as xs:string",
        "false"
    )]
    public async Task ConstructorFunctionItem_HasTheFieldTypesAndTheRecordTypeAsItsSignature(
        string query,
        string value
    ) => await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments(
        "declare record local:AB(a as xs:integer, b as xs:integer); declare function local:f() as local:AB { local:AB(1, 2) }; local:f#0 instance of fn() as record(a, b)"
    )]
    [Arguments(
        "declare record local:list(value as item()*, next as local:list?); declare function local:f() as local:list { { 'value': 1 } }; local:f#0 instance of fn() as record(value as item()*, next as local:list?)"
    )]
    [Arguments(
        "declare record local:list(value as item()*, next as local:list?); declare record local:list2(value as item()*, next as local:list2?); declare function local:f() as local:list { { 'value': 1 } }; local:f#0 instance of fn() as record(value as item()*, next as local:list2?)"
    )]
    [Arguments(
        "declare record local:list(value as item()*, next as local:list?); declare function local:f() as local:list { { 'value': 1 } }; local:f#0 instance of fn() as record(value as item()*, next as record(value, next)?)"
    )]
    [Arguments(
        "declare record local:yin(yan as local:yan?); declare record local:yan(yin as local:yin?); declare function local:f() as local:yin { {} }; local:f#0 instance of fn() as record(yan as local:yan?)"
    )]
    public async Task LabeledRecordType_IsNoSubtypeOfARecordTestInAFunctionType(string query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var split = query.LastIndexOf("; ", StringComparison.Ordinal) + 2;

        await Assert
            .That(RunAt($"{query[..split]}string({query[split..]})", XQueryVersion.V40))
            .IsEqualTo(("false", string.Empty));
    }

    [Test]
    [Arguments(
        "declare function local:f() as record(a, b) { {'a': 1, 'b': 2} }; string(local:f#0 instance of fn() as record(a, b))",
        "true"
    )]
    [Arguments(
        "string((fn() as record(a as xs:integer) { {'a': 1} }) instance of fn() as record(a as xs:integer))",
        "true"
    )]
    public async Task RecordTest_InAFunctionType_StillMatchesAFunctionWithTheSameRecordTest(
        string query,
        string value
    ) => await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("declare record local:a(x); declare record local:b extends local:a(x); 1")]
    [Arguments("declare record local:a(%fixed x := 1); declare record local:b extends local:a(x); 1")]
    [Arguments(
        "declare record local:a(x); declare record local:b extends local:a(y); declare record local:c extends local:b(x); 1"
    )]
    public async Task DerivedRecord_ThatRedeclaresAFieldWithoutFixingBoth_IsXPST0021(string query) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo("XPST0021");

    [Test]
    [Arguments(
        "declare record local:a(%fixed x as xs:integer := 1); declare record local:b extends local:a(%fixed x as xs:string := ''); 1",
        "XQST0155"
    )]
    [Arguments("declare record local:a extends local:b(x); declare record local:b extends local:a(y); 1", "XQST0155")]
    [Arguments("declare record local:a(x, x); 1", "XQST0021")]
    public async Task DerivedRecord_WithABadBaseOrDuplicateField_KeepsItsStaticError(string query, string code) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo(code);

    [Test]
    public async Task DerivedRecord_ThatRedeclaresAFixedFieldWithTheTypeOfItself_IsDeclared() =>
        await Assert
            .That(
                RunAt(
                    "declare record local:a(%fixed next as local:a? := ()); declare record local:b extends local:a(%fixed next as local:b? := ()); string-join((local:b() instance of local:a, local:a() instance of local:b) ! string(), ' ')",
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(("true false", string.Empty));

    [Test]
    public async Task RecordCalledWithAnUnknownField_IsXPTY0004() =>
        await Assert
            .That(RunAt("declare record coord(x, y); coord(1, 3)('z')", XQueryVersion.V40).Code)
            .IsEqualTo("XPTY0004");

    [Test]
    [Arguments("declare record coord(x, y); string(coord(1, 3)('y'))", "3")]
    [Arguments("string(count(map { 'a': 1 }('z')))", "0")]
    [Arguments("string(count({ 'a': 1 }('z')))", "0")]
    public async Task RecordCalledWithAKnownField_AndMapCalledWithAnUnknownKey_AreUnchanged(
        string query,
        string value
    ) => await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    public async Task MapType_WithALabeledRecordTypeAsItsKey_IsXPST0152() =>
        await Assert
            .That(
                RunAt(
                    "declare variable $cplx as map(local:key-type, item()*) := {'real': 0, 'imag': 1}; declare record local:key-type (real as xs:double, imag as xs:double); 1",
                    XQueryVersion.V40
                ).Code
            )
            .IsEqualTo("XPST0152");

    [Test]
    [Arguments(
        "declare record local:yin (yan as local:yan?); declare record local:yan (yin as local:yin?); declare variable $x as local:yin := {}; count($x?*)",
        "0"
    )]
    [Arguments("declare variable $v as xs:double := 1; string($v instance of xs:double)", "true")]
    [Arguments(
        "declare record local:p(x as xs:integer); declare variable $v as local:p := {'x': 1}; string($v?x)",
        "1"
    )]
    public async Task DeclaredVariable_UnderVersion40_IsCoercedToItsType(string query, string value) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    public async Task DeclaredVariable_UnderVersion31_IsNotCoerced() =>
        await Assert
            .That(RunAt("declare variable $v as xs:double := 1; $v", XQueryVersion.V31).Code)
            .IsEqualTo("XPTY0004");

    [Test]
    public async Task DeclaredVariable_WithAValueThatDoesNotConvert_IsXPTY0004UnderVersion40() =>
        await Assert
            .That(RunAt("declare variable $v as xs:integer := 1.5; $v", XQueryVersion.V40).Code)
            .IsEqualTo("XPTY0004");

    [Test]
    public async Task Constraint_IsEvaluatedForACandidateThatIsNoInstanceYet() =>
        await Assert
            .That(
                RunAt(
                    "declare function local:is-pos($x) { $x instance of local:pos }; declare record local:pos(x as xs:integer) where not(local:is-pos(.)); string((local:pos(2) but with {'x': 3})?x)",
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(("3", string.Empty));

    [Test]
    [Arguments(
        "declare record local:integer(v as xs:integer); declare record local:boolean(v as xs:boolean); declare record local:string(v as xs:string); declare record local:duration(v as xs:duration); declare function local:f($x as (local:integer | local:boolean | local:string | local:duration)) { typeswitch ($x) { case local:integer return 'N' case local:boolean return 'B' case local:duration return 'D' default return '?' } }; local:f({'v': 42})",
        "N"
    )]
    [Arguments(
        "declare function local:f($x as (local:integer | local:boolean)) { typeswitch ($x) { case local:integer return 'N' case local:boolean return 'B' default return '?' } }; declare record local:integer(v as xs:integer); declare record local:boolean(v as xs:boolean); local:f({'v': true()})",
        "B"
    )]
    [Arguments(
        "declare record local:p(v as xs:integer); let $x as (local:p | xs:string) := {'v': 1} return string($x?v)",
        "1"
    )]
    public async Task ChoiceOfRecordTypes_ConvertsAMapToTheFirstAlternativeThatAcceptsIt(string query, string value) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    public async Task ChoiceOfRecordTypes_WithAMapThatNoAlternativeAccepts_IsXPTY0004() =>
        await Assert
            .That(
                RunAt(
                    "declare record local:a(v as xs:integer); declare record local:b(v as xs:boolean); declare function local:f($x as (local:a | local:b)) { 1 }; local:f({'v': 'text'})",
                    XQueryVersion.V40
                ).Code
            )
            .IsEqualTo("XPTY0004");

    [Test]
    [Arguments(
        "declare record local:point(x := 2, y := 3, z := 4); let $r := local:point(5, y := ?) return string-join($r(17)?* ! string(), ' ')",
        "5 17 4"
    )]
    [Arguments(
        "declare record local:point(x := 2, y := 3, z := 4); let $f := local:point(?, 7, ?) return string-join($f(1, 9)?* ! string(), ' ')",
        "1 7 9"
    )]
    [Arguments(
        "declare record local:point(x := 2, y := 3, z := 4); string-join(local:point(z := 9)?* ! string(), ' ')",
        "2 3 9"
    )]
    [Arguments(
        "declare record local:p(x, y, z := 4); string-join((1 to 2) ! (local:p(., y := ?)(17)?x ! string()), ' ')",
        "1 2"
    )]
    [Arguments(
        "declare record local:point(x := 2, y := 3, z := 4); let $f := local:point(y := ?, x := ?) return string-join($f(1, 2)?* ! string(), ' ')",
        "1 2 4"
    )]
    [Arguments(
        "declare record local:point(x := 2, y := 3, z := 4); let $placeholder1 := 8 let $f := local:point($placeholder1, y := ?) return string-join($f(17)?* ! string(), ' ')",
        "8 17 4"
    )]
    public async Task ConstructorFunction_WithAPlaceholder_IsAPartialApplication(string query, string value) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    public async Task ConstructorFunction_WithAPositionalPlaceholderAndAKeyword_IsXPST0017() =>
        await Assert
            .That(RunAt("declare record local:point(x := 2, y := 3); local:point(?, y := 1)", XQueryVersion.V40).Code)
            .IsEqualTo("XPST0017");

    [Test]
    [Arguments(
        "declare record R(q as xs:QName); (map{'q': 'xml:id'} cast as R)?q => namespace-uri-from-QName() => string()",
        "http://www.w3.org/XML/1998/namespace"
    )]
    [Arguments(
        "declare namespace p = 'urn:p'; declare record R(q as xs:QName); (map{'q': 'p:a'} cast as R)?q => namespace-uri-from-QName() => string()",
        "urn:p"
    )]
    public async Task CastToALabeledRecord_ResolvesPrefixesOfQNameFieldsWithTheStaticNamespacesOfTheQuery(
        string query,
        string expected
    ) => await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));
}
