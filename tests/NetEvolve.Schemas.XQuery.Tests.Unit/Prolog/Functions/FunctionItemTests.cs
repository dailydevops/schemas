namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Functions;

using System;
using System.Threading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Modules;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// Declared functions as function items (XQuery 3.0, sections "Named Function References", "Inline Function Expressions", "Partial Function Application" and
/// "Dynamic Function Calls", and <c>fn:function-lookup</c>), for a function of the main module and for an imported one, with synthetic queries.
/// </summary>
public class FunctionItemTests
{
    private const string Lib = ModuleFixture.Lib;
    private const string Local = "http://www.w3.org/2005/xquery-local-functions";
    private const string MainProlog =
        "declare function local:inc($x as xs:integer) as xs:integer { $x + 1 }; "
        + "declare function local:add($x as xs:integer, $y as xs:integer) as xs:integer { $x + $y }; ";
    private const string Import = $"import module namespace l = \"{Lib}\" at \"lib.xq\"; ";
    private const string LibraryText =
        $"module namespace l = \"{Lib}\"; "
        + "declare function l:inc($x as xs:integer) as xs:integer { $x + 1 }; "
        + "declare function l:add($x as xs:integer, $y as xs:integer) as xs:integer { $x + $y };";

    private static (string Value, string Code) RunMain(string query) => RunGuarded(MainProlog + query, null);

    private static (string Value, string Code) RunImported(string query) =>
        RunGuarded(Import + query, new InMemoryModuleResolver().Add(Lib, "lib.xq", LibraryText));

    // Runs on a thread with the 1 MB stack that Windows gives by default, so that a recursion that is not bounded in time fails the run.
    private static (string Value, string Code) RunOnSmallStack(string query, InMemoryModuleResolver? resolver = null)
    {
        (string Value, string Code) outcome = default;
        Exception? failure = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    outcome = RunGuarded(query, resolver);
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

    private static (string Value, string Code) RunGuarded(string query, InMemoryModuleResolver? resolver)
    {
        var compiled = XQueryCompiler.TryCompile(query, null, resolver, null, XQueryVersion.V30);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            var code = failure.Diagnostic.Code;
            return (
                string.Empty,
                code.Length > 0 && code[0] == '{'
                    ? code.Substring(code.IndexOf('}', StringComparison.Ordinal) + 1)
                    : code
            );
        }
    }

    [Test]
    [Arguments("local:inc#1(2)", "3")]
    [Arguments("let $f := local:inc#1 return $f(2)", "3")]
    [Arguments("let $f := local:add#2 return $f(2, 5)", "7")]
    [Arguments("for-each((1, 2, 3), local:inc#1)", "2 3 4")]
    [Arguments("fold-left((1, 2, 3), 0, local:add#2)", "6")]
    [Arguments("function-arity(local:add#2)", "2")]
    [Arguments("local:inc#1 instance of function(xs:integer) as xs:integer", "true")]
    [Arguments("local:inc#1 instance of function(*)", "true")]
    [Arguments("local:inc#1 instance of function(xs:string) as xs:integer", "false")]
    [Arguments("let $f as function(xs:integer) as xs:integer := local:inc#1 return $f(2)", "3")]
    public async Task NamedReference_OfAMainModuleFunction_Works(string query, string expected) =>
        await Assert.That(RunMain(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("l:inc#1(2)", "3")]
    [Arguments("let $f := l:inc#1 return $f(2)", "3")]
    [Arguments("for-each((1, 2, 3), l:inc#1)", "2 3 4")]
    [Arguments("fold-left((1, 2, 3), 0, l:add#2)", "6")]
    [Arguments("function-arity(l:add#2)", "2")]
    [Arguments("l:inc#1 instance of function(xs:integer) as xs:integer", "true")]
    public async Task NamedReference_OfAnImportedFunction_Works(string query, string expected) =>
        await Assert.That(RunImported(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("local:missing#1")]
    [Arguments("local:inc#2")]
    public async Task NamedReference_OfAnUnknownMainModuleFunction_IsXPST0017(string query) =>
        await Assert.That(RunMain(query)).IsEqualTo((string.Empty, "XPST0017"));

    [Test]
    [Arguments("l:missing#1")]
    [Arguments("l:inc#2")]
    public async Task NamedReference_OfAnUnknownImportedFunction_IsXPST0017(string query) =>
        await Assert.That(RunImported(query)).IsEqualTo((string.Empty, "XPST0017"));

    [Test]
    [Arguments("function-lookup(QName('" + Local + "', 'inc'), 1)(2)", "3")]
    [Arguments("function-lookup(QName('" + Local + "', 'add'), 2)(2, 5)", "7")]
    [Arguments("exists(function-lookup(QName('" + Local + "', 'inc'), 1))", "true")]
    [Arguments("exists(function-lookup(QName('" + Local + "', 'inc'), 2))", "false")]
    [Arguments("exists(function-lookup(QName('" + Local + "', 'nothing'), 1))", "false")]
    [Arguments(
        "function-lookup(QName('" + Local + "', 'inc'), 1) instance of function(xs:integer) as xs:integer",
        "true"
    )]
    public async Task FunctionLookup_OfAMainModuleFunction_Works(string query, string expected) =>
        await Assert.That(RunMain(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("function-lookup(QName('" + Lib + "', 'inc'), 1)(2)", "3")]
    [Arguments("function-lookup(QName('" + Lib + "', 'add'), 2)(2, 5)", "7")]
    [Arguments("exists(function-lookup(QName('" + Lib + "', 'inc'), 1))", "true")]
    [Arguments("exists(function-lookup(QName('" + Lib + "', 'inc'), 3))", "false")]
    public async Task FunctionLookup_OfAnImportedFunction_Works(string query, string expected) =>
        await Assert.That(RunImported(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("function-lookup(QName('" + Local + "', 'inc'), 1)(2, 3)", "XPTY0004")]
    [Arguments("function-lookup(QName('" + Local + "', 'inc'), 1)('banana')", "XPTY0004")]
    public async Task FunctionLookup_CalledWithTheWrongArguments_IsXPTY0004(string query, string code) =>
        await Assert.That(RunMain(query)).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("local:add(?, 10)(5)", "15")]
    [Arguments("local:add(1, ?)(5)", "6")]
    [Arguments("local:add(?, ?)(5, 6)", "11")]
    [Arguments("let $p := local:add(?, 10) return for-each((1, 2), $p)", "11 12")]
    [Arguments("function-arity(local:add(?, 10))", "1")]
    public async Task PartialApplication_OfAMainModuleFunction_Works(string query, string expected) =>
        await Assert.That(RunMain(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("l:add(?, 10)(5)", "15")]
    [Arguments("l:add(1, ?)(5)", "6")]
    [Arguments("for-each((1, 2), l:add(?, 10))", "11 12")]
    public async Task PartialApplication_OfAnImportedFunction_Works(string query, string expected) =>
        await Assert.That(RunImported(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare variable $k := 10; function($x) { $x + $k }(5)", "15")]
    [Arguments("declare variable $k := 10; let $f := function($x) { $x + $k } return $f(5)", "15")]
    [Arguments("for $i in (1, 2, 3) return (function() { $i * 2 })()", "2 4 6")]
    [Arguments(
        "let $fs := for $i in (1, 2, 3) return function() { $i * 2 } return for-each($fs, function($f) { $f() })",
        "2 4 6"
    )]
    [Arguments("declare function local:make($n as xs:integer) { function($x) { $x + $n } }; local:make(3)(4)", "7")]
    [Arguments(
        "declare variable $k := 10; declare function local:use() { function($x) { $x + $k } }; local:use()(5)",
        "15"
    )]
    [Arguments("declare function local:twice($f, $x) { $f($f($x)) }; local:twice(function($x) { $x * 3 }, 2)", "18")]
    [Arguments("declare function local:twice($f, $x) { $f($f($x)) }; local:twice(local:inc#1, 2)", "4")]
    public async Task InlineFunction_ClosesOverGlobalFlworAndParameterVariables(string query, string expected) =>
        await Assert.That(RunMain(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task InlineFunction_InAnImportedFunction_ClosesOverItsParameter() =>
        await Assert
            .That(
                RunGuarded(
                    Import + "l:make(3)(4)",
                    new InMemoryModuleResolver().Add(
                        Lib,
                        "lib.xq",
                        LibraryText + " declare function l:make($n as xs:integer) { function($x) { $x + $n } };"
                    )
                )
            )
            .IsEqualTo(("7", string.Empty));

    [Test]
    [Arguments("local:f#1(0)")]
    [Arguments("let $g := local:f#1 return $g(0)")]
    [Arguments("function-lookup(QName('" + Local + "', 'f'), 1)(0)")]
    [Arguments("local:h(local:f#1, 0)")]
    [Arguments("local:f(0)")]
    public async Task UnboundedRecursion_ThroughAFunctionItemOfTheMainModule_StopsWithTheRecursionLimit(string call) =>
        await Assert
            .That(
                RunOnSmallStack(
                    "declare function local:f($n) { let $g := local:f#1 return $g($n + 1) }; "
                        + "declare function local:h($g, $n) { $g($n) }; "
                        + call
                )
            )
            .IsEqualTo((string.Empty, "XP0003"));

    [Test]
    [Arguments("declare function local:f($g, $n) { $g($g, $n + 1) }; local:f(function($g, $n) { $g($g, $n + 1) }, 0)")]
    [Arguments("declare function local:f($n) { function() { local:f($n + 1)() } }; local:f(0)()")]
    public async Task UnboundedRecursion_ThroughAnInlineFunction_StopsWithTheRecursionLimit(string query) =>
        await Assert.That(RunOnSmallStack(query)).IsEqualTo((string.Empty, "XP0003"));

    [Test]
    [Arguments("l:r#1(0)")]
    [Arguments("function-lookup(QName('" + Lib + "', 'r'), 1)(0)")]
    [Arguments("l:r(0)")]
    public async Task UnboundedRecursion_ThroughAFunctionItemOfAnImportedFunction_StopsWithTheRecursionLimit(
        string call
    ) =>
        await Assert
            .That(
                RunOnSmallStack(
                    Import + call,
                    new InMemoryModuleResolver().Add(
                        Lib,
                        "lib.xq",
                        LibraryText + " declare function l:r($n) { let $g := l:r#1 return $g($n + 1) };"
                    )
                )
            )
            .IsEqualTo((string.Empty, "XP0003"));

    [Test]
    public async Task FunctionLookup_DuringTheInitializationOfAVariable_SeesTheDeclaredFunctions() =>
        await Assert
            .That(
                RunGuarded(
                    "declare variable $f := function-lookup(QName('"
                        + Local
                        + "', 'one'), 0); declare function local:one() { 1 }; $f()",
                    null
                )
            )
            .IsEqualTo(("1", string.Empty));

    [Test]
    public async Task NamedReference_InTheInitializerOfAVariable_RunsAFunctionThatReadsALaterVariable() =>
        await Assert
            .That(
                RunGuarded(
                    "declare variable $f := local:plus#2; declare function local:plus($x, $y) { $x + $y + $a }; "
                        + "declare variable $a := function-arity($f); $f(3, 4)",
                    null
                )
            )
            .IsEqualTo(("9", string.Empty));
}
