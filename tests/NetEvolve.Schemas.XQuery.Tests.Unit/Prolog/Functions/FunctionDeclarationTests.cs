namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Functions;

using System;
using System.Threading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>User-defined function declarations and calls (XQuery 1.0, section 4.15) with synthetic queries.</summary>
public class FunctionDeclarationTests
{
    private const string Local = "http://www.w3.org/2005/xquery-local-functions";

    // Runs a query on a thread with the 1 MB stack that Windows gives by default, so that a recursion that is not bounded in time fails the run.
    private static (string Value, string Code) RunOnSmallStack(
        string query,
        Action<XPathEvaluationContext>? configure = null
    )
    {
        (string Value, string Code) outcome = default;
        Exception? failure = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    outcome = RunConfigured(query, configure);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            },
            1024 * 1024
        );
        thread.Start();
        thread.Join();
        return failure is null ? outcome : throw new InvalidOperationException("The run failed.", failure);
    }

    // The engine codes of the limits carry their namespace in front of the local name.
    private static string LocalCode(string code) =>
        code.Length > 0 && code[0] == '{' ? code.Substring(code.IndexOf('}', StringComparison.Ordinal) + 1) : code;

    private static (string Value, string Code) RunConfigured(string query, Action<XPathEvaluationContext>? configure)
    {
        var compiled = XQueryCompiler.TryCompile(query);
        if (!compiled.Success)
        {
            return (string.Empty, LocalCode(compiled.Diagnostic.Code));
        }

        try
        {
            using var context = new XPathEvaluationContext();
            configure?.Invoke(context);
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, LocalCode(failure.Diagnostic.Code));
        }
    }

    [Test]
    [Arguments(
        "declare function local:add($a as xs:integer, $b as xs:integer) as xs:integer { $a + $b }; local:add(1, 2)",
        "3"
    )]
    [Arguments("declare function local:one() { 1 }; local:one()", "1")]
    [Arguments("declare function local:one ( ) { 1 }; local:one ()", "1")]
    [Arguments("declare function local:id($x) { $x }; local:id((1, 2, 3))", "1 2 3")]
    [Arguments("declare function local:id($x) { $x }; for $i in (1, 2) return local:id($i + 1)", "2 3")]
    [Arguments("declare function local:twice($x) { ($x, $x) }; local:twice(local:twice(1))", "1 1 1 1")]
    [Arguments("declare namespace p = \"urn:synthetic\"; declare function p:f() { 4 }; p:f()", "4")]
    [Arguments("declare function local:f() { 1 }; declare function local:g() { 2 }; (local:f(), local:g())", "1 2")]
    public async Task Call_EvaluatesTheBodyWithTheArguments(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "declare default function namespace \"" + Local + "\"; declare function twice($x) { $x * 2 }; twice(4)",
        "8"
    )]
    [Arguments("declare default function namespace \"urn:synthetic\"; declare function f() { 3 }; f()", "3")]
    public async Task Call_OfAnUnprefixedName_UsesTheDefaultFunctionNamespace(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("xs:QName", "xs:untypedAtomic(\"xml:space\")", XQueryVersion.V10, "XPTY0004")]
    [Arguments("xs:QName", "xs:untypedAtomic(\"xml:space\")", XQueryVersion.V30, "XPTY0117")]
    [Arguments("xs:QName", "xs:untypedAtomic(\"xml:space\")", XQueryVersion.V31, "XPTY0117")]
    [Arguments("xs:QName?", "<e>local</e>", XQueryVersion.V10, "XPTY0004")]
    [Arguments("xs:NOTATION", "<e>local</e>", XQueryVersion.V31, "XPTY0117")]
    public async Task Call_WithAnUntypedArgumentForANamespaceSensitiveType_RaisesATypeError(
        string type,
        string argument,
        XQueryVersion version,
        string expected
    )
    {
        var compiled = XQueryCompiler.TryCompile(
            $"declare function local:f($q as {type}) {{ $q }}; local:f({argument})",
            version: version
        );
        await Assert.That(compiled.Success).IsTrue();
        using var context = new XPathEvaluationContext();

        var failure = Assert.Throws<XPathException>(() => _ = compiled.Program!.Evaluate(context));

        await Assert.That(LocalCode(failure.Diagnostic.Code)).IsEqualTo(expected);
    }

    [Test]
    public async Task Call_OverloadedByArity_PicksTheFunctionOfTheNumberOfArguments() =>
        await Assert
            .That(
                Run(
                    "declare function local:f() { 'none' }; declare function local:f($a) { 'one' }; declare function local:f($a, $b) { 'two' }; (local:f(), local:f(1), local:f(1, 2))"
                )
            )
            .IsEqualTo(("none one two", string.Empty));

    [Test]
    public async Task Call_OfAFunctionDeclaredLater_IsResolved() =>
        await Assert
            .That(Run("declare function local:a() { local:b() + 1 }; declare function local:b() { 7 }; local:a()"))
            .IsEqualTo(("8", string.Empty));

    [Test]
    [Arguments(
        "declare function local:odd($x as xs:integer) as xs:boolean { if ($x = 0) then false() else local:even($x - 1) }; declare function local:even($x as xs:integer) as xs:boolean { if ($x = 0) then true() else local:odd($x - 1) }; (local:even(10), local:even(7), local:odd(7))",
        "true false true"
    )]
    [Arguments(
        "declare function local:fact($n as xs:integer) as xs:integer { if ($n lt 2) then 1 else $n * local:fact($n - 1) }; local:fact(10)",
        "3628800"
    )]
    [Arguments(
        "declare function local:sum($n as xs:integer) as xs:integer { if ($n = 0) then 0 else $n + local:sum($n - 1) }; local:sum(30)",
        "465"
    )]
    public async Task Call_ThatRecurses_ReachesItsBaseCase(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare function local:n($x as xs:integer) { $x + 1 }; local:n(xs:untypedAtomic('4'))", "5")]
    [Arguments("declare function local:n($x as xs:integer) { $x + 1 }; local:n(element a { 4 })", "5")]
    [Arguments("declare function local:d($x as xs:double) { $x }; local:d(3) instance of xs:double", "true")]
    [Arguments("declare function local:f($x as xs:float) { $x }; local:f(3) instance of xs:float", "true")]
    [Arguments(
        "declare function local:s($x as xs:string) { $x }; local:s(xs:anyURI('urn:a')) instance of xs:string",
        "true"
    )]
    [Arguments(
        "declare function local:s() as xs:string { xs:untypedAtomic('a') }; local:s() instance of xs:string",
        "true"
    )]
    [Arguments("declare function local:f() as xs:float { 4.0 }; local:f() instance of xs:float", "true")]
    [Arguments("declare function local:f() as xs:integer { element e { 1 } }; local:f()", "1")]
    [Arguments("declare function local:f($x as xs:integer*) as xs:integer { count($x) }; local:f(())", "0")]
    [Arguments("declare function local:f($x as item()*) as xs:integer { count($x) }; local:f((1, 'a', 2.5))", "3")]
    [Arguments("declare function local:f($x as element()?) as xs:integer { count($x) }; local:f(())", "0")]
    [Arguments("declare function local:f($a, $b as xs:integer, $c) { $a + $b + $c }; local:f(1, 2, 3)", "6")]
    public async Task Call_AppliesTheFunctionConversionRules(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare function local:add($a as xs:integer, $b as xs:integer) { $a + $b }; local:add('x', 1)")]
    [Arguments("declare function local:add($a as xs:integer, $b as xs:integer) { $a + $b }; local:add(1.5, 1)")]
    [Arguments("declare function local:add($a as xs:integer, $b as xs:integer) { $a + $b }; local:add((1, 2), 1)")]
    [Arguments("declare function local:add($a as xs:integer, $b as xs:integer) { $a + $b }; local:add((), 1)")]
    [Arguments("declare function local:f($a as xs:integer) { $a }; local:f(1.0)")]
    [Arguments("declare function local:f($a as node()) { $a }; local:f(1)")]
    [Arguments("declare function local:f($a as element(foo)) { $a }; local:f(element bar { })")]
    [Arguments("declare function local:f($a as xs:integer) { $a }; local:f(xs:untypedAtomic('x1'))")]
    public async Task Call_WithAnArgumentThatDoesNotConvert_IsAnError(string query)
    {
        var (_, code) = Run(query);
        await Assert.That(code is "XPTY0004" or "FORG0001").IsTrue();
    }

    [Test]
    [Arguments("declare function local:f($a as xs:integer) { $a }; local:f('x')")]
    [Arguments("declare function local:f($a as xs:integer) { $a }; local:f((1, 2))")]
    [Arguments("declare function local:f($a as xs:integer) { $a }; local:f(())")]
    public async Task Call_WithAnArgumentOfAnotherType_IsAnXPTY0004(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments("declare function local:f() as xs:integer { 'x' }; local:f()")]
    [Arguments("declare function local:f() as xs:integer { 1.0 }; local:f()")]
    [Arguments("declare function local:f() as item() { () }; local:f()")]
    [Arguments("declare function local:f() as xs:integer { (1, 2) }; local:f()")]
    [Arguments("declare function local:f() as empty-sequence() { 1 }; local:f()")]
    [Arguments("declare function local:f() as element(foo) { element bar { } }; local:f()")]
    public async Task Call_WithAResultThatDoesNotConvert_IsAnXPTY0004(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments("declare function local:f($a) { 1 }; declare function local:f($b) { 2 }; 1", "XQST0034")]
    [Arguments(
        "declare function local:f($a as xs:integer) { 1 }; declare function local:f($a as xs:string) { 2 }; 1",
        "XQST0034"
    )]
    [Arguments(
        "declare function local:f() as xs:integer { 1 }; declare function local:f() as xs:string { 'a' }; 1",
        "XQST0034"
    )]
    [Arguments("declare function local:f() external; declare function local:f() { 1 }; 1", "XQST0034")]
    [Arguments("declare function local:f($a, $a) { 1 }; 1", "XQST0039")]
    [Arguments("declare function local:f($a as xs:integer, $b, $a as xs:string) { 1 }; 1", "XQST0039")]
    [Arguments(
        "declare namespace p = \"urn:synthetic\"; declare namespace q = \"urn:synthetic\"; declare function local:f($p:a, $q:a) { 1 }; 1",
        "XQST0039"
    )]
    [Arguments("declare function f() { 1 }; 1", "XQST0045")]
    [Arguments("declare function fn:f() { 1 }; 1", "XQST0045")]
    [Arguments("declare function xs:f() { 1 }; 1", "XQST0045")]
    [Arguments("declare function xml:f() { 1 }; 1", "XQST0045")]
    [Arguments(
        "declare namespace p = \"http://www.w3.org/2001/XMLSchema-instance\"; declare function p:f() { 1 }; 1",
        "XQST0045"
    )]
    [Arguments(
        "declare namespace p = \"http://www.w3.org/2001/XMLSchema\"; declare function p:f() { 1 }; 1",
        "XQST0045"
    )]
    [Arguments(
        "declare namespace p = \"http://www.w3.org/2005/xpath-functions\"; declare function p:f() { 1 }; 1",
        "XQST0045"
    )]
    [Arguments("declare default function namespace \"\"; declare function f() { 1 }; 1", "XQST0060")]
    [Arguments("declare function nope:f() { 1 }; 1", "XPST0081")]
    [Arguments("declare function local:f($nope:a) { 1 }; 1", "XPST0081")]
    [Arguments("declare function local:f($a as nope:t) { 1 }; 1", "XPST0081")]
    [Arguments("declare function local:f($a as xs:nope) { 1 }; 1", "XPST0051")]
    [Arguments("declare function local:f() as xs:nope { 1 }; 1", "XPST0051")]
    public async Task Declaration_ThatIsNotValid_IsAStaticError(string query, string code) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("declare function local:f() { }; 1")]
    [Arguments("declare function local:f() { 1 } 1")]
    [Arguments("declare function local:f() 1; 1")]
    [Arguments("declare function local:f( { 1 }; 1")]
    [Arguments("declare function local:f($a as) { 1 }; 1")]
    [Arguments("declare function local:f($a,) { 1 }; 1")]
    [Arguments("declare function local:f(a) { 1 }; 1")]
    [Arguments("declare function local:f() as { 1 }; 1")]
    [Arguments("declare function local:f() { 1 ; 1")]
    [Arguments("declare function { 1 }; 1")]
    [Arguments("declare function local:f() { 1 }; declare namespace p = \"urn:synthetic\"; 1")]
    public async Task Declaration_ThatDoesNotParse_IsAnXPST0003(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    [Arguments("declare function local:if() { 1 }; local:if()", "1")]
    [Arguments("declare function local:typeswitch() { 2 }; local:typeswitch()", "2")]
    [Arguments(
        "declare default function namespace \"" + Local + "\"; declare function element() { 3 }; local:element()",
        "3"
    )]
    [Arguments(
        "declare default function namespace \"" + Local + "\"; declare function node() { 4 }; local:node()",
        "4"
    )]
    [Arguments(
        "declare default function namespace \"" + Local + "\"; declare function text() { 5 }; local:text()",
        "5"
    )]
    [Arguments("declare function local:_() { 6 }; local:_()", "6")]
    public async Task Declaration_OfAReservedWordInTheName_IsAFunction(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare function local:count($x) { 42 }; local:count((1, 2, 3))", "42")]
    [Arguments("declare function local:not($x) { $x }; local:not(true())", "true")]
    [Arguments("declare function local:true() { 'mine' }; (local:true(), true())", "mine true")]
    [Arguments("declare function local:position() { 7 }; (5, 6)[local:position() = 7]", "5 6")]
    [Arguments("declare function local:e() { element e { } }; local:e() is local:e()", "false")]
    public async Task Call_OfAFunctionNamedLikeABuiltIn_IsTheUserFunction(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare function local:f() { 1 }; local:f(1)")]
    [Arguments("declare function local:f($a) { 1 }; local:f()")]
    [Arguments("declare function local:MyFunction() { 1 }; local:myFunction()")]
    [Arguments("declare function local:f() { local:nope() }; 1")]
    [Arguments("declare function local:f() external; local:f()")]
    [Arguments("declare function local:f($a as xs:integer) external; local:f(1)")]
    public async Task Call_OfAFunctionThatDoesNotExist_IsAnXPST0017(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPST0017"));

    [Test]
    public async Task ExternalDeclaration_NotCalled_IsValid() =>
        await Assert
            .That(Run("declare function local:ext($a as xs:integer) as xs:integer external; 1"))
            .IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments("declare variable $g := 10; declare function local:f() { $g + 1 }; local:f()", "11")]
    [Arguments("declare variable $g := 10; declare function local:f($g) { $g }; (local:f(2), $g)", "2 10")]
    [Arguments("declare variable $v := local:f(); declare function local:f() { 5 }; $v", "5")]
    [Arguments(
        "declare variable $a := 1; declare function local:f() { $a }; declare variable $b := local:f() + 1; $b",
        "2"
    )]
    [Arguments(
        "declare variable $a := 1; declare function local:f() as xs:integer { $a }; declare variable $b := 2; declare function local:g() as xs:integer { $b }; (local:f(), local:g())",
        "1 2"
    )]
    public async Task Body_SeesTheGlobalVariablesDeclaredBeforeIt(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare function local:f() { $later }; declare variable $later := 1; 1", "XPST0008")]
    [Arguments("declare function local:f() { $y }; let $y := 1 return local:f()", "XPST0008")]
    [Arguments("declare function local:f($a) { $b }; declare function local:g($b) { 0 }; 1", "XPST0008")]
    [Arguments("declare function local:f($a) { 0 }; $a", "XPST0008")]
    [Arguments("declare function local:f() { . }; local:f()", "XPDY0002")]
    [Arguments("declare function local:f() { . }; (5)[local:f() = 5]", "XPDY0002")]
    [Arguments("declare function local:f() { position() }; (5)[local:f() = 1]", "XPDY0002")]
    [Arguments("declare variable $a := local:f(); declare function local:f() { $a }; $a", "XQST0054")]
    public async Task Body_SeesOnlyItsParametersAndTheEarlierGlobals(string query, string code) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("declare function local:g($n) { $n * 10 }; for $n in (1, 2) return (local:g($n), $n)", "10 1 20 2")]
    [Arguments("declare function local:f($n) { if ($n = 0) then () else (local:f($n - 1), $n) }; local:f(3)", "1 2 3")]
    [Arguments(
        "declare function local:f($n) { for $n in ($n, $n + 10) return ($n, if ($n lt 3) then local:f($n + 5) else ()) }; local:f(1)",
        "1 6 16 11"
    )]
    [Arguments(
        "declare function local:f($n) { let $n := $n + 1 return if ($n lt 4) then ($n, local:f($n), $n) else $n }; local:f(0)",
        "1 2 3 4 3 2 1"
    )]
    [Arguments(
        "declare function local:f($n) { some $n in ($n, 5) satisfies $n gt 3 }; let $n := 1 return (local:f($n), $n)",
        "true 1"
    )]
    [Arguments(
        "declare function local:f($n) { typeswitch ($n) case $n as xs:integer return $n + 1 default return 0 }; for $n in (1, 'a') return (local:f($n), $n)",
        "2 1 0 a"
    )]
    public async Task Parameters_AreScopedToTheCallAndRestoredAfterIt(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    // A host that declares the variable $x in the static context and binds it in the evaluation context.
    private static (string Value, string Code) RunWithHostVariable(string query)
    {
        var name = new XPathQName(string.Empty, "x");
        var staticContext = XPathStaticContext.Default.ToBuilder().WithVariable(name).Build();
        var compiled = XQueryCompiler.TryCompile(query, staticContext);
        if (!compiled.Success)
        {
            return (string.Empty, LocalCode(compiled.Diagnostic.Code));
        }

        try
        {
            using var context = new XPathEvaluationContext();
            context.Variables.Set(name, XdmSequence.Create(XdmItem.FromInteger(99)));
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, LocalCode(failure.Diagnostic.Code));
        }
    }

    [Test]
    [Arguments("$x", "99")]
    [Arguments("declare function local:f() { $x }; local:f()", "99")]
    [Arguments("declare function local:f() { $x }; for $x in (1, 2) return local:f()", "99 99")]
    [Arguments("declare function local:f() { $x }; let $x := 5 return (local:f(), $x)", "99 5")]
    [Arguments("declare function local:f($x) { $x }; for $x in (1, 2) return local:f($x + 10)", "11 12")]
    [Arguments("declare function local:f($x) { $x }; (local:f(5), $x)", "5 99")]
    [Arguments("declare function local:g() { $x }; declare function local:f($x) { local:g() }; local:f(1)", "99")]
    [Arguments("declare variable $x := 7; declare function local:f() { $x }; local:f()", "7")]
    public async Task Body_SeesTheVariablesOfTheHostAsTheyWereWhenTheEvaluationStarted(string query, string expected) =>
        await Assert.That(RunWithHostVariable(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Body_ReadingAHostVariableThatIsNotBound_IsAnXPDY0002()
    {
        var name = new XPathQName(string.Empty, "x");
        var staticContext = XPathStaticContext.Default.ToBuilder().WithVariable(name).Build();
        var program = XQueryCompiler.Compile("declare function local:f() { $x }; local:f()", staticContext);
        using var context = new XPathEvaluationContext();
        var thrown = Assert.Throws<XPathException>(() => program.Evaluate(context));
        await Assert.That(LocalCode(thrown!.Diagnostic.Code)).IsEqualTo("XPDY0002");
    }

    [Test]
    public async Task Program_EvaluatedTwice_GivesTheSameValue()
    {
        var compiled = XQueryCompiler.TryCompile(
            "declare function local:f($n as xs:integer) as xs:integer { if ($n = 0) then 0 else $n + local:f($n - 1) }; local:f(10)"
        );
        await Assert.That(compiled.Success).IsTrue();
        using var first = new XPathEvaluationContext();
        using var second = new XPathEvaluationContext();
        await Assert.That(Render(compiled.Program!.Evaluate(first))).IsEqualTo("55");
        await Assert.That(Render(compiled.Program!.Evaluate(second))).IsEqualTo("55");
        await Assert.That(Render(compiled.Program!.Evaluate(first))).IsEqualTo("55");
    }

    [Test]
    [Arguments("declare function local:f($n) { local:f($n + 1) }; local:f(0)")]
    [Arguments("declare function local:f($n as xs:integer) as xs:integer { local:f($n + 1) }; local:f(0)")]
    [Arguments(
        "declare function local:a($n) { local:b($n + 1) }; declare function local:b($n) { local:a($n + 1) }; local:a(0)"
    )]
    [Arguments("declare function local:f($n) { (1)[local:f($n + 1)] }; local:f(0)")]
    [Arguments("declare function local:f($n) { for $i in (1) return local:f($n + 1) }; local:f(0)")]
    [Arguments("declare function local:f($n) { element e { local:f($n + 1) } }; local:f(0)")]
    [Arguments(
        "declare function local:f($n) { string-join((for $i in (1) return string(local:f($n + 1))), '') }; local:f(0)"
    )]
    [Arguments(
        "declare function local:f($n) { if ($n lt 0) then 1 else local:f($n + 1) + local:f($n + 2) }; local:f(0)"
    )]
    [Arguments("declare variable $v := local:f(0); declare function local:f($n) { local:f($n + 1) }; $v")]
    public async Task UnboundedRecursion_StopsWithTheLimitErrorOnASmallStack(string query) =>
        await Assert.That(RunOnSmallStack(query)).IsEqualTo((string.Empty, "XP0003"));

    [Test]
    public async Task UnboundedRecursion_LeavesTheContextUsable()
    {
        var failing = XQueryCompiler.Compile("declare function local:f($n) { local:f($n + 1) }; local:f(0)");
        var working = XQueryCompiler.Compile("declare function local:f($n) { $n * 2 }; local:f(4)");
        using var context = new XPathEvaluationContext();
        var thrown = Assert.Throws<XPathException>(() => failing.Evaluate(context));
        await Assert.That(LocalCode(thrown!.Diagnostic.Code)).IsEqualTo("XP0003");
        await Assert.That(Render(working.Evaluate(context))).IsEqualTo("8");
    }

    [Test]
    public async Task Recursion_WithALowerDepthLimit_StopsEarlier()
    {
        const string Query =
            "declare function local:sum($n as xs:integer) as xs:integer { if ($n = 0) then 0 else $n + local:sum($n - 1) }; local:sum(30)";
        var limited = RunConfigured(Query, static context =>
            context.Limits = XPathLimits.Default.WithMaxRecursionDepth(10)
        );
        await Assert.That(limited).IsEqualTo((string.Empty, "XP0003"));
        await Assert.That(RunConfigured(Query, configure: null)).IsEqualTo(("465", string.Empty));
    }

    [Test]
    public async Task Recursion_BeyondTheWorkBudget_StopsWithTheBudgetError()
    {
        const string Query =
            "declare function local:g($n as xs:integer) as xs:integer { if ($n = 0) then 1 else local:g($n - 1) + local:g($n - 1) }; local:g(10)";
        var spent = RunConfigured(Query, static context => context.WorkBudget = new XPathWorkBudget(500));
        await Assert.That(spent).IsEqualTo((string.Empty, "XP0010"));
        var enough = RunConfigured(Query, static context => context.WorkBudget = new XPathWorkBudget(1_000_000));
        await Assert.That(enough).IsEqualTo(("1024", string.Empty));
    }

    [Test]
    public async Task Recursion_WithACancelledToken_IsCancelledInsideTheCalls(CancellationToken testToken)
    {
        testToken.ThrowIfCancellationRequested();
        var program = XQueryCompiler.Compile(
            "declare function local:g($n as xs:integer) as xs:integer { if ($n = 0) then 1 else local:g($n - 1) + local:g($n - 1) }; local:g(12)"
        );
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(testToken);
        await cancellation.CancelAsync();
        using var context = new XPathEvaluationContext { CancellationToken = cancellation.Token };
        _ = Assert.Throws<OperationCanceledException>(() => program.Evaluate(context));
    }
}
