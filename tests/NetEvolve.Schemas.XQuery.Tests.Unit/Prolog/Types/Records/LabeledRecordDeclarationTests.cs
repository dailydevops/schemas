namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Types.Records;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Types.TypeFixture;

/// <summary>The labeled record declaration <c>declare record</c> (XQuery 4.0 draft, "Labeled Record Types") with synthetic queries.</summary>
public class LabeledRecordDeclarationTests
{
    private const string Complex = "declare record local:complex(r as xs:double, i as xs:double := 0);";
    private const string Geo =
        "declare record geo:point(x as xs:double, y as xs:double); declare record geo:point3d extends geo:point(z as xs:double := 0);";

    private static string Prolog(string declarations) =>
        $"declare namespace geo = 'urn:geo'; declare namespace err = 'http://www.w3.org/2005/xqt-errors'; {declarations}";

    [Test]
    [Arguments($"{Complex} local:complex(3, 2)?r", "3")]
    [Arguments($"{Complex} local:complex(3, 2)?i", "2")]
    [Arguments($"{Complex} local:complex(3)?i", "0")]
    [Arguments($"{Complex} local:complex(3)?r instance of xs:double", "true")]
    [Arguments($"{Complex} local:complex(3) instance of local:complex", "true")]
    [Arguments($"{Complex} map:size(local:complex(3))", "2")]
    [Arguments($"{Complex} map{{'r': 3, 'i': 0}} instance of local:complex", "false")]
    [Arguments($"{Complex} local:complex(1) instance of map(xs:string, xs:double)", "true")]
    public async Task Constructor_BuildsTheRecordWithTheDefaultsOfTheOmittedFields(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments($"{Complex} local:complex(r := 1, i := 5)?i", "5")]
    [Arguments($"{Complex} local:complex(1, i := 5)?i", "5")]
    [Arguments($"{Complex} local:complex(r := 7)?i", "0")]
    public async Task Constructor_WithKeywordArguments_BuildsTheRecord(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments($"{Complex} local:complex()")]
    [Arguments($"{Complex} local:complex(1, 2, 3)")]
    public async Task Constructor_WithAnArityOutsideItsRange_IsAnXPST0017(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPST0017"));

    [Test]
    [Arguments($"{Complex} string((map{{'r': xs:untypedAtomic('+INF')}} cast as local:complex)?r)")]
    [Arguments($"{Complex} string(local:complex(xs:untypedAtomic('+INF'))?r)")]
    [Arguments($"{Complex} string((map{{'r': '+INF'}} cast as local:complex)?r)")]
    public async Task FieldCast_OfPlusInf_IsInfinity(string query) =>
        await Assert.That(Run40(query)).IsEqualTo(("INF", string.Empty));

    [Test]
    public async Task Constructor_WithAValueOfTheWrongType_IsAnXPTY0004() =>
        await Assert.That(Run40($"{Complex} local:complex('x')")).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments($"{Complex} (map{{'r': 1, 'i': 2, 'extra': 3}} cast as local:complex) => map:size()", "2")]
    [Arguments($"{Complex} (map{{'r': 1}} cast as local:complex)?i", "0")]
    [Arguments($"{Complex} (map{{'r': 1}} cast as local:complex) instance of local:complex", "true")]
    [Arguments($"{Complex} map{{'r': 1}} castable as local:complex", "true")]
    [Arguments($"{Complex} map{{'i': 1}} castable as local:complex", "false")]
    public async Task CastAs_WithAMap_DiscardsUndefinedEntriesAndAppliesDefaults(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments($"{Complex} declare function local:f($c as local:complex) {{ $c?i }}; local:f(map{{'r': 1}})", "0")]
    [Arguments(
        $"{Complex} declare function local:f($c as local:complex) {{ $c?r }}; local:f(map{{'r': 4, 'i': 1}})",
        "4"
    )]
    [Arguments($"{Complex} declare function local:f() as local:complex {{ map{{'r': 1}} }}; local:f()?i", "0")]
    [Arguments($"{Complex} declare variable $v as local:complex := local:complex(2); $v?r", "2")]
    [Arguments(
        $"{Complex} declare variable $v as local:complex* := (local:complex(2), local:complex(3)); count($v)",
        "2"
    )]
    [Arguments($"{Complex} let $c as local:complex := map{{'r': 8}} return $c?r", "8")]
    public async Task Coercion_OfAMap_BuildsTheRecordInSignaturesAndVariables(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments($"{Complex} declare function local:f($c as local:complex) {{ 1 }}; local:f(map{{'i': 1}})")]
    [Arguments($"{Complex} declare function local:f($c as local:complex) {{ 1 }}; local:f(map{{'r': 1, 'extra': 1}})")]
    [Arguments($"{Complex} declare function local:f($c as local:complex) {{ 1 }}; local:f(1)")]
    public async Task Coercion_OfAValueThatIsNoRecord_IsAnXPTY0004(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments(
        "declare record local:p(x as xs:integer, %fixed kind as xs:string := 'point'); local:p(1)?kind",
        "point"
    )]
    [Arguments(
        "declare record local:p(x as xs:integer, %fixed kind as xs:string := 'point'); local:p(1) instance of local:p",
        "true"
    )]
    [Arguments(
        "declare record local:p(x as xs:integer, %fixed kind as xs:string := 'point'); (map{'x': 1} cast as local:p)?kind",
        "point"
    )]
    [Arguments(
        "declare record local:p(x as xs:integer, %fixed kind as xs:string := 'point'); declare function local:f($p as local:p) { $p?kind }; local:f(map{'x': 1})",
        "point"
    )]
    [Arguments("declare record local:p(x as xs:integer, %fixed kind := 'point'); local:p(1)?kind", "point")]
    public async Task FixedField_HasTheValueOfItsInitializerInEveryInstance(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task FixedField_IsNoParameterOfTheConstructor() =>
        await Assert
            .That(
                Run40(
                    "declare record local:p(x as xs:integer, %fixed kind as xs:string := 'point'); local:p(1, 'other')"
                )
            )
            .IsEqualTo((string.Empty, "XPST0017"));

    [Test]
    public async Task FixedField_GivenAnotherValueByCasting_IsAnXPTY0004() =>
        await Assert
            .That(
                Run40(
                    "declare record local:p(x as xs:integer, %fixed kind as xs:string := 'point'); map{'x': 1, 'kind': 'other'} cast as local:p"
                )
            )
            .IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments($"{Geo} geo:point3d(1, 2) instance of geo:point3d", "true")]
    [Arguments($"{Geo} geo:point3d(1, 2) instance of geo:point", "true")]
    [Arguments($"{Geo} geo:point3d(1, 2)?z = 0", "true")]
    [Arguments($"{Geo} not(geo:point(1, 2) instance of geo:point3d)", "true")]
    [Arguments($"{Geo} geo:point3d(1, 2, 5)?z", "5")]
    [Arguments($"{Geo} (geo:point3d(1, 2) coerce as geo:point) instance of geo:point3d", "true")]
    [Arguments($"{Geo} declare function local:f($p as geo:point) {{ $p?x }}; local:f(geo:point3d(7, 8))", "7")]
    [Arguments($"{Geo} (geo:point(1, 2) cast as geo:point3d)?z", "0")]
    public async Task Extends_InheritsTheFieldsAndIsASubtype(string query, string expected) =>
        await Assert.That(Run40(Prolog(query))).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "declare record geo:place extends geo:point3d(name as xs:string); geo:place(1, 2, name := 'Origin')?name",
        "Origin"
    )]
    [Arguments("declare record geo:place extends geo:point3d(name as xs:string); geo:place(1, 2, 5, 'Origin')?z", "5")]
    [Arguments(
        "declare record geo:place extends geo:point3d(name as xs:string); geo:place(1, 2, name := 'Origin')?z",
        "0"
    )]
    public async Task Extends_WithARequiredFieldAfterAnOptionalOne_NeedsAKeywordToSkipIt(
        string tail,
        string expected
    ) => await Assert.That(Run40(Prolog($"{Geo} {tail}"))).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Extends_WithARequiredFieldAfterAnOptionalOne_RejectsThePositionalCallThatSkipsIt() =>
        await Assert
            .That(
                Run40(
                    Prolog(
                        $"{Geo} declare record geo:place extends geo:point3d(name as xs:string); geo:place(1, 2, 'Origin')"
                    )
                )
            )
            .IsEqualTo((string.Empty, "XPST0017"));

    [Test]
    public async Task Extends_WithARedeclaredFixedField_ReplacesTheInheritedOneInPlace()
    {
        const string shapes =
            "declare record geo:shape(%fixed area as fn(geo:shape) as xs:double := fn { 0 }); "
            + "declare record geo:circle extends geo:shape(radius as xs:double, %fixed area := fn { 3 * ?radius * ?radius }); "
            + "declare record geo:square extends geo:shape(side as xs:double, %fixed area := fn { ?side * ?side });";

        await Assert
            .That(Run40(Prolog($"{shapes} for $s in (geo:circle(1), geo:square(2)) return $s =?> area()")))
            .IsEqualTo(("3 4", string.Empty));
        await Assert
            .That(Run40(Prolog($"{shapes} (geo:circle(1) coerce as geo:shape) =?> area()")))
            .IsEqualTo(("3", string.Empty));
        await Assert
            .That(Run40(Prolog($"{shapes} (geo:circle(1) cast as geo:shape) =?> area()")))
            .IsEqualTo(("0", string.Empty));
    }

    [Test]
    [Arguments(
        "declare record geo:unit-point extends geo:point() where ?x * ?x + ?y * ?y = 1; geo:unit-point(0, 1)?y",
        "1"
    )]
    [Arguments(
        "declare record geo:unit-point extends geo:point() where ?x * ?x + ?y * ?y = 1; geo:unit-point(0, 1) instance of geo:point",
        "true"
    )]
    [Arguments(
        "declare record geo:unit-point extends geo:point() where ?x * ?x + ?y * ?y = 1; try { geo:unit-point(1, 1) } catch err:XPDY0157 { 'invalid' }",
        "invalid"
    )]
    [Arguments("declare record local:pos(n as xs:integer) where ?n > 0; (map{'n': 3} cast as local:pos)?n", "3")]
    [Arguments("declare record local:pos(n as xs:integer) where ?n > 0; map{'n': 3} castable as local:pos", "true")]
    public async Task Constraint_IsCheckedWhenARecordIsMade(string tail, string expected) =>
        await Assert.That(Run40(Prolog($"{Geo} {tail}"))).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare record geo:unit-point extends geo:point() where ?x * ?x + ?y * ?y = 1; geo:unit-point(1, 1)")]
    [Arguments("declare record local:pos(n as xs:integer) where ?n > 0; local:pos(0)")]
    [Arguments("declare record local:pos(n as xs:integer) where ?n > 0; map{'n': -1} cast as local:pos")]
    [Arguments(
        "declare record local:pos(n as xs:integer) where ?n > 0; declare function local:f($p as local:pos) { 1 }; local:f(map{'n': 0})"
    )]
    public async Task Constraint_ThatIsViolated_IsAnXPDY0157(string tail) =>
        await Assert.That(Run40(Prolog($"{Geo} {tail}"))).IsEqualTo((string.Empty, "XPDY0157"));

    [Test]
    public async Task Constraint_OfABaseType_AppliesToTheDerivedRecord() =>
        await Assert
            .That(
                Run40(
                    Prolog(
                        "declare record geo:base(n as xs:integer) where ?n > 0; declare record geo:derived extends geo:base(m as xs:integer); geo:derived(0, 1)"
                    )
                )
            )
            .IsEqualTo((string.Empty, "XPDY0157"));

    [Test]
    public async Task Constraint_RaisingAnError_PassesTheErrorThrough()
    {
        await Assert
            .That(Run40("declare record local:r(n as xs:integer) where error(); local:r(1)"))
            .IsEqualTo((string.Empty, "FOER0000"));
        await Assert
            .That(Run40("declare record local:r(n as xs:integer) where xs:integer('x') = 1; local:r(1)"))
            .IsEqualTo((string.Empty, "FORG0001"));
        await Assert
            .That(
                Run40("declare record local:r(n as xs:integer) where error(); try { local:r(1) } catch * { 'caught' }")
            )
            .IsEqualTo(("caught", string.Empty));
    }

    [Test]
    public async Task Constraint_ObservesTheWorkBudget()
    {
        var (value, code) = Run40With(
            "declare record local:r(n as xs:integer) where count(for $i in 1 to 100000 return $i) > 0; local:r(1)",
            static context => context.WorkBudget = new XPathWorkBudget(50)
        );

        await Assert.That(value).IsEqualTo(string.Empty);
        await Assert.That(code).IsEqualTo("{urn:netevolve:schemas:xpath}XP0010");
    }

    [Test]
    public async Task Constraint_ObservesTheCancellationToken(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await source.CancelAsync();
        var compiled = XQueryCompiler.TryCompile(
            "declare record local:r(n as xs:integer) where count(for $i in 1 to 5000 return $i) > 0; local:r(1)",
            version: XQueryVersion.V40
        );
        using var context = new XPathEvaluationContext { CancellationToken = source.Token };

        await Assert.That(() => compiled.Program!.Evaluate(context)).Throws<OperationCanceledException>();
    }

    [Test]
    [Arguments(
        "declare variable $d := 5; declare function local:def() { 7 }; declare record local:r(a as xs:integer := $d, b as xs:integer := local:def()); local:r()?a + local:r()?b",
        "12"
    )]
    [Arguments("declare record local:r(a as xs:integer := 1 + 2); local:r()?a", "3")]
    [Arguments("declare record local:r(a as xs:integer := 1, b as xs:integer := ?a); 1", "1")]
    public async Task Initializer_SeesTheVariablesAndFunctionsOfTheModule(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Initializer_DependingOnTheFocus_IsAnXPDY0002() =>
        await Assert
            .That(Run40("declare record local:r(a as xs:integer := .); (1, 2)[local:r()?a]"))
            .IsEqualTo((string.Empty, "XPDY0002"));

    private const string Calc =
        "declare namespace calc = 'urn:calc'; declare type calc:expr as (calc:num | calc:negate); declare record calc:num(value as xs:double); declare record calc:negate(operand as calc:expr);";

    [Test]
    [Arguments($"{Calc} calc:negate(calc:num(1))?operand?value", "1")]
    [Arguments($"{Calc} calc:negate(calc:negate(calc:num(2)))?operand?operand?value", "2")]
    [Arguments($"{Calc} calc:negate(calc:num(1)) instance of calc:expr", "true")]
    public async Task Constructor_WithAFieldOfAChoiceOfRecordNames_BuildsTheRecord(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        $"{Calc} declare record calc:mixed(value as (calc:num | xs:integer)); calc:mixed(calc:num(1))?value?value",
        "1"
    )]
    [Arguments($"{Calc} declare record calc:mixed(value as (calc:num | xs:integer)); calc:mixed(3)?value", "3")]
    public async Task Constructor_WithAFieldOfAChoiceOfARecordNameAndAnAtomicType_ConvertsTheValue(
        string query,
        string expected
    ) => await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments($"{Calc} calc:negate(1)")]
    [Arguments($"{Calc} calc:negate(map{{'other': 1}})")]
    public async Task Constructor_WithAFieldValueMatchingNoRecordName_IsAnXPTY0004(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPTY0004"));

    // A plain map is converted to the first record type of the union that accepts it, as it is for the parameter of a function (XPath 4.0, Coercion Rules).
    [Test]
    public async Task Constructor_WithAMapThatTheFirstRecordNameAccepts_ConvertsTheMap() =>
        await Assert
            .That(Run40($"{Calc} calc:negate(map{{'value': 3}})?operand instance of calc:num"))
            .IsEqualTo(("true", string.Empty));

    [Test]
    [Arguments(
        "declare type calc:expr as (calc:num | calc:negate); declare record calc:num(value as xs:double); declare record calc:negate(operand as calc:expr); calc:num(1) instance of calc:expr",
        "true"
    )]
    [Arguments(
        "declare type calc:expr as (calc:num | calc:negate); declare record calc:num(value as xs:double); declare record calc:negate(operand as calc:expr); map{'operand': 1} instance of calc:expr",
        "false"
    )]
    [Arguments(
        "declare record local:tree(children as local:tree*); count(local:tree((local:tree(()), local:tree(())))?children)",
        "2"
    )]
    [Arguments("declare record local:node(next as local:node?); count(local:node(())?next)", "0")]
    [Arguments(
        "declare record local:node(next as local:node?); local:node(local:node(())) instance of local:node",
        "true"
    )]
    [Arguments(
        "declare record local:a(b as local:b?); declare record local:b(a as local:a?); local:a(local:b(())) instance of local:a",
        "true"
    )]
    public async Task Record_MayBeRecursive(string query, string expected) =>
        await Assert.That(Run40($"declare namespace calc = 'urn:calc'; {query}")).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare record local:r(a as xs:integer, a as xs:string); 1")]
    public async Task Record_WithADuplicateFieldName_IsAnXQST0021(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XQST0021"));

    [Test]
    [Arguments("declare record local:a(x as xs:integer); declare record local:b extends local:a(x as xs:integer); 1")]
    [Arguments(
        "declare record local:a(%fixed x as xs:integer := 1); declare record local:b extends local:a(x as xs:integer); 1"
    )]
    public async Task DerivedRecord_ThatRedeclaresAFieldWithoutFixingBoth_IsAnXPST0021(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPST0021"));

    [Test]
    [Arguments("declare type local:t as xs:integer; declare record local:t(x as xs:integer); 1")]
    [Arguments("declare record local:t(x as xs:integer); declare type local:t as xs:integer; 1")]
    [Arguments("declare record local:t(x as xs:integer); declare record local:t(y as xs:integer); 1")]
    public async Task Record_WithTheNameOfAnotherDeclaredType_IsAnXQST0146(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XQST0146"));

    [Test]
    [Arguments("declare type local:t as xs:integer; declare record local:r extends local:t(); 1")]
    [Arguments("declare record local:r extends local:nothing(); 1")]
    [Arguments("declare record local:r extends local:r(); 1")]
    [Arguments("declare record local:a extends local:b(); declare record local:b extends local:a(); 1")]
    [Arguments(
        "declare record local:a(%fixed x as xs:integer := 1); declare record local:b extends local:a(%fixed x as xs:string := 'a'); 1"
    )]
    public async Task Extends_OfAnythingButAnAcyclicLabeledRecord_IsAnXQST0155(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XQST0155"));

    [Test]
    [Arguments("declare record local:r(a as local:nothing); 1")]
    public async Task Field_WithAnUnknownType_IsAnXPST0051(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPST0051"));

    [Test]
    [Arguments("declare %private %public record local:r(a as xs:integer); 1", "XQST0106")]
    [Arguments("declare record xs:r(a as xs:integer); 1", "XQST0045")]
    public async Task Declaration_WithAnInvalidNameOrAnnotation_IsAStaticError(string query, string code) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments(XQueryVersion.V10)]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Declaration_BelowLevel40_IsASyntaxError(XQueryVersion level) =>
        await Assert.That(RunAt("declare record local:r(a as xs:integer); 1", level).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("declare record local:r(a as xs:integer := 1 2); 1")]
    [Arguments("declare record local:r(%fixed a as xs:integer); 1")]
    [Arguments("declare record local:r(a as xs:integer,); 1")]
    [Arguments("declare record local:r(a as xs:integer) where; 1")]
    [Arguments("declare record local:r(a as xs:integer) 1")]
    public async Task Declaration_WithInvalidSyntax_IsAnXPST0003(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    public async Task ConstructorAndFunction_OfOneNameAndArity_IsAnXQST0034() =>
        await Assert
            .That(Run40("declare record local:r(a as xs:integer); declare function local:r($a) { 1 }; 1"))
            .IsEqualTo((string.Empty, "XQST0034"));

    [Test]
    public async Task PublicRecord_OfAnImportedModule_IsUsableWithItsConstructor()
    {
        var lib = Library(
            "a",
            LibA,
            "declare variable $a:base := 10; declare record a:p(x as xs:integer, y as xs:integer := $a:base) where ?x >= 0;"
        );
        var prolog = Import("a", LibA);

        await Assert.That(Run40($"{prolog} a:p(1)?y", (LibA, lib))).IsEqualTo(("10", string.Empty));
        await Assert.That(Run40($"{prolog} a:p(1) instance of a:p", (LibA, lib))).IsEqualTo(("true", string.Empty));
        await Assert.That(Run40($"{prolog} a:p(x := 4)?x", (LibA, lib))).IsEqualTo(("4", string.Empty));
        await Assert
            .That(Run40($"{prolog} (map{{'x': 2}} cast as a:p)?y", (LibA, lib)))
            .IsEqualTo(("10", string.Empty));
        await Assert
            .That(
                Run40($"{prolog} declare function local:f($p as a:p) {{ $p?x }}; local:f(map{{'x': 3}})", (LibA, lib))
            )
            .IsEqualTo(("3", string.Empty));
        await Assert.That(Run40($"{prolog} a:p(-1)", (LibA, lib))).IsEqualTo((string.Empty, "XPDY0157"));
    }

    [Test]
    public async Task PrivateRecord_OfAnImportedModule_IsNotVisible()
    {
        var lib = Library(
            "a",
            LibA,
            "declare %private record a:p(x as xs:integer); declare function a:f() { a:p(1)?x };"
        );
        var prolog = Import("a", LibA);

        await Assert.That(Run40($"{prolog} a:f()", (LibA, lib))).IsEqualTo(("1", string.Empty));
        await Assert.That(Run40($"{prolog} a:p(1)", (LibA, lib)).Code).IsEqualTo("XPST0017");
        await Assert.That(Run40($"{prolog} map{{'x': 1}} cast as a:p", (LibA, lib)).Code).IsEqualTo("XPST0051");
    }

    [Test]
    public async Task Extends_OfAnImportedRecord_MergesTheFieldsAcrossModules()
    {
        var lib = Library("a", LibA, "declare record a:p(x as xs:integer, y as xs:integer := 7);");
        var prolog = Import("a", LibA);
        var query = $"{prolog} declare record local:q extends a:p(z as xs:integer := 9);";

        await Assert.That(Run40($"{query} local:q(1)?y", (LibA, lib))).IsEqualTo(("7", string.Empty));
        await Assert.That(Run40($"{query} local:q(1, 2, 3)?z", (LibA, lib))).IsEqualTo(("3", string.Empty));
        await Assert.That(Run40($"{query} local:q(1) instance of a:p", (LibA, lib))).IsEqualTo(("true", string.Empty));
    }

    [Test]
    public async Task Library_WithAPublicRecordOutsideItsTargetNamespace_IsAnXQST0048()
    {
        var lib = Library("a", LibA, "declare namespace o = 'urn:other'; declare record o:r(x as xs:integer);");

        await Assert.That(Run40($"{Import("a", LibA)} 1", (LibA, lib)).Code).IsEqualTo("XQST0048");
    }

    [Test]
    public async Task Record_InNoNamespace_HasAConstructorInNoNamespace() =>
        await Assert.That(Run40("declare record point(x as xs:integer); point(1)?x")).IsEqualTo(("1", string.Empty));

    [Test]
    public async Task Table_IsNotSharedBetweenQueries()
    {
        var first = Run40("declare record local:r(a as xs:integer); local:r(1)?a");
        var second = Run40("local:r(1)?a");

        await Assert.That(first).IsEqualTo(("1", string.Empty));
        await Assert.That(second).IsEqualTo((string.Empty, "XPST0017"));
    }
}
