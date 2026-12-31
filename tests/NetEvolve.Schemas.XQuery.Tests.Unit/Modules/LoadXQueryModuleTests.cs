namespace NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Modules.DynamicModuleFixture;

/// <summary>
/// <c>fn:load-xquery-module</c> (Functions and Operators 3.1, 16.3.1) through the module provider that the XQuery package registers: the module text
/// comes from the resolver of the static context, never from the engine itself, and the function stays denied without one.
/// </summary>
public class LoadXQueryModuleTests
{
    private static DynamicResolver Served() =>
        new DynamicResolver().Add(Basic, BasicModule).Add(External, ExternalModule);

    private static (string Value, string Code) Query(string body, DynamicResolver? resolver = null) =>
        Run(body, resolver ?? Served());

    [Test]
    [Arguments(
        "load-xquery-module('urn:synthetic:dyn:basic')('variables')(QName('urn:synthetic:dyn:basic', 'two'))",
        "2"
    )]
    [Arguments(
        "load-xquery-module('urn:synthetic:dyn:basic', map{})('variables')(QName('urn:synthetic:dyn:basic', 'one'))",
        "1"
    )]
    [Arguments(
        "load-xquery-module('urn:synthetic:dyn:basic')('functions')(QName('urn:synthetic:dyn:basic', 'add'))(1)(5)",
        "7"
    )]
    [Arguments(
        "load-xquery-module('urn:synthetic:dyn:basic')('functions')(QName('urn:synthetic:dyn:basic', 'add'))(2)(5, 6)",
        "11"
    )]
    [Arguments(
        "load-xquery-module('urn:synthetic:dyn:basic')('functions')(QName('urn:synthetic:dyn:basic', 'zero'))(0)()",
        "0"
    )]
    public async Task Load_ReturnsTheVariablesAndFunctionsOfTheModule(
        string body,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Query(body)).IsEqualTo((expected, string.Empty));
    }

    [Test]
    public async Task Load_UnderXQuery40_KeepsTheAnnotationsOfAFunction(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var resolver = new DynamicResolver().Add(
            "urn:synthetic:dyn:annotated",
            "module namespace a = 'urn:synthetic:dyn:annotated'; declare %a:note('n') function a:f() { 1 };"
        );

        await Assert
            .That(
                Run(
                    "load-xquery-module('urn:synthetic:dyn:annotated', map{})('functions')(QName('urn:synthetic:dyn:annotated', 'f'))(0) ! string-join(function-annotations(.)?*, ' ')",
                    resolver,
                    version: NetEvolve.Schemas.XQuery.Api.XQueryVersion.V40
                )
            )
            .IsEqualTo(("n", string.Empty));
    }

    [Test]
    public async Task Load_UnderXQuery40_ConvertsPlusInfInTheGlobals(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served()
            .Add(
                "urn:synthetic:dyn:inf",
                "module namespace i = 'urn:synthetic:dyn:inf'; declare variable $i:n := string(number('+INF'));"
            );

        await Assert
            .That(
                Run(
                    "load-xquery-module('urn:synthetic:dyn:inf')('variables')(QName('urn:synthetic:dyn:inf', 'n'))",
                    resolver,
                    version: XQueryVersion.V40
                )
            )
            .IsEqualTo(("INF", string.Empty));
    }

    [Test]
    public async Task Load_UnderXQuery40_CallsAVariableThatHoldsARecursiveFunction(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served()
            .Add(
                "urn:synthetic:dyn:rec",
                "module namespace r = 'urn:synthetic:dyn:rec'; declare variable $r:f := fn($n) { if ($n gt 0) then $r:f($n - 1) + 1 else 0 };"
            );

        await Assert
            .That(
                Run(
                    "load-xquery-module('urn:synthetic:dyn:rec')('variables')(QName('urn:synthetic:dyn:rec', 'f'))(3)",
                    resolver,
                    version: XQueryVersion.V40
                )
            )
            .IsEqualTo(("3", string.Empty));
    }

    [Test]
    public async Task Load_DoesNotExposeTheContextItemDeclarationAsAVariable(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served()
            .Add(
                "urn:synthetic:dyn:focus",
                "module namespace f = 'urn:synthetic:dyn:focus'; declare context item as xs:integer external; declare variable $f:twice := . * 2;"
            );

        await Assert
            .That(
                Query(
                    "let $v := load-xquery-module('urn:synthetic:dyn:focus', map{'context-item': 4})('variables') return (map:size($v), $v(QName('urn:synthetic:dyn:focus', 'twice')))",
                    resolver
                )
            )
            .IsEqualTo(("1 8", string.Empty));
    }

    [Test]
    public async Task Load_ResultHasTheKeysVariablesAndFunctionsOnly(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Query(
                    "let $m := load-xquery-module('urn:synthetic:dyn:basic') return (map:size($m), sort(map:keys($m)))"
                )
            )
            .IsEqualTo(("2 functions variables", string.Empty));
    }

    [Test]
    public async Task Load_FunctionsOfOneNameShareAnEntryKeyedByArity(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Query(
                    "let $f := load-xquery-module('urn:synthetic:dyn:basic')('functions') return (map:size($f), sort(map:keys($f(QName('urn:synthetic:dyn:basic', 'add')))))"
                )
            )
            .IsEqualTo(("3 1 2", string.Empty));
    }

    [Test]
    public async Task Load_KeysAreQNamesInTheNamespaceOfTheModule(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Query(
                    "let $v := load-xquery-module('urn:synthetic:dyn:basic')('variables') return sort(for $k in map:keys($v) return string(local-name-from-QName($k)) || '=' || string(namespace-uri-from-QName($k)))"
                )
            )
            .IsEqualTo(("one=urn:synthetic:dyn:basic two=urn:synthetic:dyn:basic", string.Empty));
    }

    [Test]
    public async Task Load_DoesNotExposeWhatTheModuleImports(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served()
            .Add(
                "urn:synthetic:dyn:outer",
                "module namespace o = 'urn:synthetic:dyn:outer'; import module namespace b = 'urn:synthetic:dyn:basic'; declare variable $o:own := $b:two * 10; declare function o:own() { b:add(1) };"
            );

        await Assert
            .That(
                Query(
                    "let $m := load-xquery-module('urn:synthetic:dyn:outer') return (map:size($m('variables')), map:size($m('functions')), $m('variables')(QName('urn:synthetic:dyn:outer', 'own')), empty($m('variables')(QName('urn:synthetic:dyn:basic', 'one'))), $m('functions')(QName('urn:synthetic:dyn:outer', 'own'))(0)())",
                    resolver
                )
            )
            .IsEqualTo(("1 1 20 true 3", string.Empty));
    }

    [Test]
    public async Task Load_FunctionReadsTheGlobalsOfItsModuleWhenCalledFromACallerWithGlobalsOfItsOwn(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Query(
                    "declare variable $g := 10; declare function local:go($f) { $f(1) + $g }; local:go(load-xquery-module('urn:synthetic:dyn:basic')('functions')(QName('urn:synthetic:dyn:basic', 'add'))(1))"
                )
            )
            .IsEqualTo(("13", string.Empty));
    }

    [Test]
    public async Task Load_FunctionOfTheCallerRunsInsideTheModule(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Query(
                    "declare variable $g := 10; let $m := load-xquery-module('urn:synthetic:dyn:basic') return $m('functions')(QName('urn:synthetic:dyn:basic', 'apply'))(2)(function($x) { $x + $g }, 5)"
                )
            )
            .IsEqualTo(("15", string.Empty));
    }

    [Test]
    public async Task Load_FromInsideALibraryFunction(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served()
            .Add(
                "urn:synthetic:dyn:outer",
                "module namespace o = 'urn:synthetic:dyn:outer'; declare function o:inner() { load-xquery-module('urn:synthetic:dyn:basic')('variables')(QName('urn:synthetic:dyn:basic', 'two')) };"
            );

        await Assert
            .That(
                Query(
                    "load-xquery-module('urn:synthetic:dyn:outer')('functions')(QName('urn:synthetic:dyn:outer', 'inner'))(0)()",
                    resolver
                )
            )
            .IsEqualTo(("2", string.Empty));
    }

    [Test]
    public async Task Load_AsAFunctionItem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Query(
                    "let $f := load-xquery-module#1 return $f('urn:synthetic:dyn:basic')('variables')(QName('urn:synthetic:dyn:basic', 'two'))"
                )
            )
            .IsEqualTo(("2", string.Empty));
    }

    [Test]
    public async Task Load_TwiceWithDifferentExternalValues_KeepsTheValuesApart(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Query(
                    "let $q := QName('urn:synthetic:dyn:external', 'v'), $a := load-xquery-module('urn:synthetic:dyn:external', map{'variables': map{$q: 'a'}}), $b := load-xquery-module('urn:synthetic:dyn:external', map{'variables': map{$q: 'b'}}) return ($a('functions')(QName('urn:synthetic:dyn:external', 'shout'))(0)(), $b('functions')(QName('urn:synthetic:dyn:external', 'shout'))(0)(), $a('functions')(QName('urn:synthetic:dyn:external', 'shout'))(0)())"
                )
            )
            .IsEqualTo(("a! b! a!", string.Empty));
    }

    [Test]
    public async Task Load_ExternalVariableOfAnotherLoadOfTheSameModule(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The value of an external variable is the result of another load; the two loads share the compiled module and nothing else.
        await Assert
            .That(
                Query(
                    "let $q := QName('urn:synthetic:dyn:external', 'v'), $a := load-xquery-module('urn:synthetic:dyn:external', map{'variables': map{$q: 'a'}}), $f := $a('functions')(QName('urn:synthetic:dyn:external', 'shout'))(0) return load-xquery-module('urn:synthetic:dyn:external', map{'variables': map{$q: $f()}})('variables')(QName('urn:synthetic:dyn:external', 'w'))"
                )
            )
            .IsEqualTo(("a!!", string.Empty));
    }

    [Test]
    public async Task Load_ExternalVariableOfAModuleThatTheModuleImports(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served()
            .Add(
                "urn:synthetic:dyn:outer",
                "module namespace o = 'urn:synthetic:dyn:outer'; import module namespace e = 'urn:synthetic:dyn:external'; declare variable $o:both := $e:w || '?';"
            );

        await Assert
            .That(
                Query(
                    "load-xquery-module('urn:synthetic:dyn:outer', map{'variables': map{QName('urn:synthetic:dyn:external', 'v'): 'x'}})('variables')(QName('urn:synthetic:dyn:outer', 'both'))",
                    resolver
                )
            )
            .IsEqualTo(("x!?", string.Empty));
    }

    [Test]
    [Arguments("load-xquery-module('urn:synthetic:dyn:external')('variables')", "XPDY0002")]
    [Arguments(
        "load-xquery-module('urn:synthetic:dyn:external', map{'variables': map{QName('urn:synthetic:dyn:external', 'v'): 1234}})",
        "FOQM0005"
    )]
    public async Task Load_ExternalVariable_MissingOrOfTheWrongType(
        string body,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Query(body)).IsEqualTo((string.Empty, code));
    }

    [Test]
    public async Task Load_ValueForAnUnknownExternalVariable_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Query(
                    "load-xquery-module('urn:synthetic:dyn:basic', map{'variables': map{QName('urn:synthetic:dyn:basic', 'nope'): 1}})('variables')(QName('urn:synthetic:dyn:basic', 'one'))"
                )
            )
            .IsEqualTo(("1", string.Empty));
    }

    [Test]
    public async Task Load_ContextItemIsTheContextOfTheGlobalVariables(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served()
            .Add(
                "urn:synthetic:dyn:ctx",
                "module namespace c = 'urn:synthetic:dyn:ctx'; declare variable $c:text := string(.);"
            );

        await Assert
            .That(
                Query(
                    "load-xquery-module('urn:synthetic:dyn:ctx', map{'context-item': <a>hi</a>})('variables')(QName('urn:synthetic:dyn:ctx', 'text'))",
                    resolver
                )
            )
            .IsEqualTo(("hi", string.Empty));
        await Assert
            .That(Query("load-xquery-module('urn:synthetic:dyn:ctx')", resolver))
            .IsEqualTo((string.Empty, "XPDY0002"));
    }

    private const string PrivateModule =
        "module namespace p = 'urn:synthetic:dyn:private';"
        + " declare variable $p:pub := 1;"
        + " declare %private variable $p:hidden := 2;"
        + " declare function p:open() { p:secret() + $p:hidden };"
        + " declare %private function p:secret() { 40 };";

    [Test]
    [Arguments("map:size(load-xquery-module('urn:synthetic:dyn:private')('variables'))", "1")]
    [Arguments("map:size(load-xquery-module('urn:synthetic:dyn:private')('functions'))", "1")]
    [Arguments(
        "empty(load-xquery-module('urn:synthetic:dyn:private')('variables')(QName('urn:synthetic:dyn:private', 'hidden')))",
        "true"
    )]
    [Arguments(
        "empty(load-xquery-module('urn:synthetic:dyn:private')('functions')(QName('urn:synthetic:dyn:private', 'secret')))",
        "true"
    )]
    [Arguments(
        "load-xquery-module('urn:synthetic:dyn:private')('functions')(QName('urn:synthetic:dyn:private', 'open'))(0)()",
        "42"
    )]
    public async Task Load_DoesNotReturnPrivateDeclarations_ButTheModuleStillUsesThem(
        string body,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DynamicResolver().Add("urn:synthetic:dyn:private", PrivateModule);

        await Assert.That(Query(body, resolver)).IsEqualTo((expected, string.Empty));
    }

    [Test]
    [Arguments("map{'context-item': 'item'}", "", "FOQM0005")]
    [Arguments("map{'context-item': <a/>}", "1", "")]
    public async Task Load_ContextItemThatDoesNotMatchTheDeclaredType_IsFOQM0005(
        string options,
        string value,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DynamicResolver().Add(
            "urn:synthetic:dyn:node",
            "module namespace n = 'urn:synthetic:dyn:node'; declare context item as node() external; declare variable $n:c := .;"
        );

        await Assert
            .That(
                Query(
                    $"count(load-xquery-module('urn:synthetic:dyn:node', {options})('variables')(QName('urn:synthetic:dyn:node', 'c')))",
                    resolver
                )
            )
            .IsEqualTo((value, code));
    }

    [Test]
    public async Task Load_TypeErrorInAnInitializer_KeepsItsOwnCode(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DynamicResolver().Add(
            "urn:synthetic:dyn:bad",
            "module namespace b = 'urn:synthetic:dyn:bad'; declare variable $b:v as xs:integer := 'text';"
        );

        await Assert
            .That(Query("load-xquery-module('urn:synthetic:dyn:bad')('variables')", resolver))
            .IsEqualTo((string.Empty, "XPTY0004"));
    }

    [Test]
    [Arguments("map{'nonexistent-option': 1}")]
    [Arguments("map{'vendor-options': map{}}")]
    [Arguments("map{'vendor-options': map{QName('urn:synthetic:vendor', 'x'): 1}}")]
    [Arguments("map{'variables': map{}}")]
    [Arguments("map{'xquery-version': 3.1}")]
    [Arguments("map{'xquery-version': 3}")]
    [Arguments("map{'xquery-version': 1.0}")]
    [Arguments("map{'location-hints': ('a.xq', 'b.xq')}")]
    [Arguments("map{'context-item': ()}")]
    public async Task Load_AcceptedOptions(string options, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served().Add(Basic, BasicModule, "a.xq").Add(Basic, BasicModule, "b.xq");

        await Assert
            .That(
                Query(
                    $"load-xquery-module('urn:synthetic:dyn:basic', {options})('variables')(QName('urn:synthetic:dyn:basic', 'one'))",
                    resolver
                )
            )
            .IsEqualTo(("1", string.Empty));
    }

    [Test]
    [Arguments("map{'xquery-version': '3.1'}", "XPTY0004")]
    [Arguments("map{'xquery-version': (3.1, 3.0)}", "XPTY0004")]
    [Arguments("map{'xquery-version': 93.7}", "FOQM0006")]
    [Arguments("map{'xquery-version': 4}", "FOQM0006")]
    [Arguments("map{'location-hints': 1}", "XPTY0004")]
    [Arguments("map{'variables': 'v'}", "XPTY0004")]
    [Arguments("map{'variables': map{'wrong': 'entry'}}", "XPTY0004")]
    [Arguments("map{'vendor-options': 42}", "XPTY0004")]
    [Arguments("map{'vendor-options': map{'wrong': 'entry'}}", "XPTY0004")]
    [Arguments("map{'context-item': (1, 2)}", "XPTY0004")]
    public async Task Load_RejectedOptions(string options, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Query($"load-xquery-module('urn:synthetic:dyn:basic', {options})"))
            .IsEqualTo((string.Empty, code));
    }

    [Test]
    public async Task Load_AsksEveryLocationHintInOrderAndSkipsTheOnesWithoutAModule(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DynamicResolver().Add(Basic, BasicModule, "second.xq");

        var result = Query(
            "load-xquery-module('urn:synthetic:dyn:basic', map{'location-hints': ('first.xq', 'second.xq', 'third.xq')})('variables')(QName('urn:synthetic:dyn:basic', 'one'))",
            resolver
        );

        await Assert.That(result).IsEqualTo(("1", string.Empty));
        await Assert
            .That(resolver.Requests)
            .IsEquivalentTo([
                "urn:synthetic:dyn:basic@first.xq",
                "urn:synthetic:dyn:basic@second.xq",
                "urn:synthetic:dyn:basic@third.xq",
            ]);
    }

    [Test]
    public async Task Load_WithoutHints_AsksOnceWithoutOne(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served();

        _ = Query("load-xquery-module('urn:synthetic:dyn:basic')", resolver);

        await Assert.That(resolver.Requests).IsEquivalentTo(["urn:synthetic:dyn:basic@-"]);
    }

    [Test]
    public async Task Load_OfTheSameModuleInALoop_AsksTheResolverOnceAndStaysWithinTheModuleCount(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served();

        var result = Run(
            "sum(for $i in 1 to 100 return load-xquery-module('urn:synthetic:dyn:basic')('variables')(QName('urn:synthetic:dyn:basic', 'two')))",
            resolver,
            maxModuleCount: 1
        );

        await Assert.That(result).IsEqualTo(("200", string.Empty));
        await Assert.That(resolver.Requests.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("load-xquery-module('')", "FOQM0001")]
    [Arguments("load-xquery-module('', map{})", "FOQM0001")]
    [Arguments("load-xquery-module('urn:synthetic:dyn:missing')", "FOQM0002")]
    [Arguments("load-xquery-module('urn:synthetic:dyn:missing', map{'location-hints': 'x.xq'})", "FOQM0002")]
    [Arguments("load-xquery-module('urn:synthetic:dyn:syntax')", "FOQM0003")]
    [Arguments("load-xquery-module('urn:synthetic:dyn:main')", "FOQM0003")]
    [Arguments("load-xquery-module('urn:synthetic:dyn:nested')", "FOQM0003")]
    [Arguments("load-xquery-module('urn:synthetic:dyn:static')", "FOQM0003")]
    [Arguments("load-xquery-module('urn:synthetic:dyn:wrong')", "FOQM0002")]
    [Arguments("load-xquery-module('urn:synthetic:dyn:dynamic')", "FOAR0001")]
    public async Task Load_Errors(string body, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served()
            .Add(
                "urn:synthetic:dyn:syntax",
                "module namespace s = 'urn:synthetic:dyn:syntax'; declare variable $s:v := ;"
            )
            .Add("urn:synthetic:dyn:main", "1 + 1")
            .Add(
                "urn:synthetic:dyn:nested",
                "module namespace n = 'urn:synthetic:dyn:nested'; import module namespace m = 'urn:synthetic:dyn:nowhere';"
            )
            .Add(
                "urn:synthetic:dyn:static",
                "module namespace s = 'urn:synthetic:dyn:static'; declare variable $s:v := $s:undeclared;"
            )
            .Add(
                "urn:synthetic:dyn:wrong",
                "module namespace w = 'urn:synthetic:dyn:other'; declare variable $w:v := 1;"
            )
            .Add(
                "urn:synthetic:dyn:dynamic",
                "module namespace d = 'urn:synthetic:dyn:dynamic'; declare variable $d:v := 1 div 0;"
            );

        await Assert.That(Query(body, resolver)).IsEqualTo((string.Empty, code));
    }

    [Test]
    public async Task Load_WithoutAResolver_IsDeniedAndAsksNothing(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run("load-xquery-module('urn:synthetic:dyn:basic')", resolver: null))
            .IsEqualTo((string.Empty, "FOQM0006"));
        await Assert
            .That(
                Run("load-xquery-module('urn:synthetic:dyn:basic', map{'location-hints': 'file:///etc/passwd'})", null)
            )
            .IsEqualTo((string.Empty, "FOQM0006"));
    }

    [Test]
    public async Task Load_ReachesOnlyTheResolverOfTheStaticContext(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DynamicResolver();

        _ = Query(
            "load-xquery-module('urn:synthetic:dyn:basic', map{'location-hints': ('file:///etc/passwd', 'http://example.invalid/m.xq')})",
            resolver
        );

        await Assert
            .That(resolver.Requests)
            .IsEquivalentTo([
                "urn:synthetic:dyn:basic@file:///etc/passwd",
                "urn:synthetic:dyn:basic@http://example.invalid/m.xq",
            ]);
    }

    [Test]
    [Arguments(XQueryVersion.V10)]
    [Arguments(XQueryVersion.V30)]
    public async Task Load_BelowTheXQuery31Level_IsNotAFunction(
        XQueryVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run("load-xquery-module('urn:synthetic:dyn:basic')", Served(), version: version))
            .IsEqualTo((string.Empty, "XPST0017"));
    }

    [Test]
    public async Task Load_OfAModuleThatLoadsItself_EndsWithTheImportDepthLimit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DynamicResolver().Add(
            "urn:synthetic:dyn:loop",
            "module namespace l = 'urn:synthetic:dyn:loop'; declare variable $l:v := load-xquery-module('urn:synthetic:dyn:loop')('variables')(QName('urn:synthetic:dyn:loop', 'v'));"
        );

        await Assert
            .That(Run("load-xquery-module('urn:synthetic:dyn:loop')", resolver))
            .IsEqualTo((string.Empty, "{urn:netevolve:schemas:xquery}XQ0002"));
    }

    [Test]
    public async Task Load_OfModulesAboveTheModuleCount_IsAnEngineError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served();

        await Assert
            .That(
                Run(
                    "count((load-xquery-module('urn:synthetic:dyn:basic'), load-xquery-module('urn:synthetic:dyn:external', map{'variables': map{QName('urn:synthetic:dyn:external', 'v'): 'x'}})))",
                    resolver,
                    maxModuleCount: 1
                )
            )
            .IsEqualTo((string.Empty, "{urn:netevolve:schemas:xquery}XQ0001"));
    }

    [Test]
    public async Task Load_StaticallyImportedAndLoadedModule_BothWork(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Run(
                    "import module namespace b = 'urn:synthetic:dyn:basic'; b:add(1) + load-xquery-module('urn:synthetic:dyn:basic')('functions')(QName('urn:synthetic:dyn:basic', 'add'))(1)(10)",
                    Served()
                )
            )
            .IsEqualTo(("15", string.Empty));
    }

    [Test]
    public async Task Load_WithACanceledToken_IsNotWrapped(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var resolver = Served();

        _ = await Assert
            .That(() =>
                Task.FromResult(
                    Run("load-xquery-module('urn:synthetic:dyn:basic')", resolver, configure: context =>
                        context.CancellationToken = source.Token
                    )
                )
            )
            .Throws<OperationCanceledException>();
    }

    private const string Escape = "urn:synthetic:dyn:escape";

    [Test]
    [Arguments("$m('functions')(QName('urn:synthetic:dyn:escape', 'ref'))(0)()(1)", "6")]
    [Arguments("$m('functions')(QName('urn:synthetic:dyn:escape', 'inline'))(0)()(1)", "6")]
    [Arguments("$m('functions')(QName('urn:synthetic:dyn:escape', 'inline-global'))(0)()(1)", "6")]
    [Arguments("$m('functions')(QName('urn:synthetic:dyn:escape', 'partial'))(0)()(10)", "16")]
    [Arguments("$m('variables')(QName('urn:synthetic:dyn:escape', 'held'))(1)", "6")]
    [Arguments("$m('variables')(QName('urn:synthetic:dyn:escape', 'held-inline'))(1)", "6")]
    public async Task Load_FunctionItemThatEscapesTheModule_KeepsTheVariablesOfItsModule(
        string call,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served().Add(Escape, EscapeModule);

        await Assert
            .That(
                Run(
                    $"declare variable $g := 100; let $m := load-xquery-module('urn:synthetic:dyn:escape') return {call}",
                    resolver
                )
            )
            .IsEqualTo((expected, string.Empty));
    }

    [Test]
    public async Task Load_FunctionItemOfAStaticallyImportedModule_ReadsItsVariablesInsideALoadedModule(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served().Add(Escape, EscapeModule);

        await Assert
            .That(
                Run(
                    "import module namespace x = 'urn:synthetic:dyn:escape'; declare variable $g := 100; let $m := load-xquery-module('urn:synthetic:dyn:basic') return $m('functions')(QName('urn:synthetic:dyn:basic', 'apply'))(2)(x:plus#1, 1)",
                    resolver
                )
            )
            .IsEqualTo(("6", string.Empty));
    }

    [Test]
    public async Task Load_FunctionItemOfOneLoadCalledInsideAFunctionOfAnother_ReadsItsOwnValues(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Query(
                    "let $q := QName('urn:synthetic:dyn:external', 'v'), $a := load-xquery-module('urn:synthetic:dyn:external', map{'variables': map{$q: 'a'}}), $b := load-xquery-module('urn:synthetic:dyn:external', map{'variables': map{$q: 'b'}}), $n := QName('urn:synthetic:dyn:external', 'shout'), $c := QName('urn:synthetic:dyn:external', 'call') return $b('functions')($c)(1)($a('functions')($n)(0))"
                )
            )
            .IsEqualTo(("a!", string.Empty));
    }

    [Test]
    public async Task Load_FunctionThatLoadsItsOwnModuleAndCallsItself_EndsWithTheRecursionLimit(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DynamicResolver().Add(
            "urn:synthetic:dyn:rec",
            "module namespace r = 'urn:synthetic:dyn:rec'; declare function r:go($n as xs:integer) as xs:integer { load-xquery-module('urn:synthetic:dyn:rec')('functions')(QName('urn:synthetic:dyn:rec', 'go'))(1)($n + 1) };"
        );
        (string Value, string Code) result = default;

        // The limit must end the recursion before the stack of a small thread is spent.
        var thread = new Thread(
            () =>
                result = Run(
                    "load-xquery-module('urn:synthetic:dyn:rec')('functions')(QName('urn:synthetic:dyn:rec', 'go'))(1)(0)",
                    resolver
                ),
            1024 * 1024
        );
        thread.Start();
        thread.Join();

        await Assert.That(result).IsEqualTo((string.Empty, "{urn:netevolve:schemas:xpath}XP0003"));
    }

    private sealed class CountingResolver : IXPathResourceResolver
    {
        public int Calls { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            return ResourceResult.Found(Encoding.UTF8.GetBytes("<d/>"), request.ResolvedUri ?? request.Reference);
        }
    }

    private const string DocModule =
        "module namespace d = 'urn:synthetic:dyn:doc'; declare variable $d:u as xs:string external; declare variable $d:d := doc($d:u);";

    [Test]
    public async Task Load_CountsTheExternalResourcesOfAllLoadsAgainstTheLimitOfTheEvaluation(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DynamicResolver().Add("urn:synthetic:dyn:doc", DocModule);
        var documents = new CountingResolver();

        var result = Run(
            "for $i in 1 to 5 return count(load-xquery-module('urn:synthetic:dyn:doc', map{'variables': map{QName('urn:synthetic:dyn:doc', 'u'): 'urn:synthetic:doc:' || $i}})('variables')(QName('urn:synthetic:dyn:doc', 'd')))",
            resolver,
            configure: context =>
            {
                context.ResourceResolver = documents;
                context.MaxExternalResources = 2;
            }
        );

        await Assert.That(result).IsEqualTo((string.Empty, "FODC0002"));
        await Assert.That(documents.Calls).IsEqualTo(2);
    }

    [Test]
    public async Task Load_DocumentOfTheModuleIsTheDocumentOfTheCaller(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DynamicResolver().Add("urn:synthetic:dyn:doc", DocModule);
        var documents = new CountingResolver();

        var result = Run(
            "doc('urn:synthetic:doc:x') is load-xquery-module('urn:synthetic:dyn:doc', map{'variables': map{QName('urn:synthetic:dyn:doc', 'u'): 'urn:synthetic:doc:x'}})('variables')(QName('urn:synthetic:dyn:doc', 'd'))",
            resolver,
            configure: context => context.ResourceResolver = documents
        );

        await Assert.That(result).IsEqualTo(("true", string.Empty));
        await Assert.That(documents.Calls).IsEqualTo(1);
    }
}
