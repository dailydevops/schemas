namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Functions;

using System;
using System.Threading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>Calls of user-defined functions in tail position, which do not keep the frames of their caller.</summary>
public class TailCallTests
{
    // Runs on a 1 MB stack, so that frames that are kept in spite of the frame bound fail the run.
    private static (string Value, string Code) RunOnSmallStack(string query)
    {
        (string Value, string Code) outcome = default;
        var thread = new Thread(() => outcome = Run(query), 1024 * 1024);
        thread.Start();
        thread.Join();
        return outcome;
    }

    [Test]
    [Arguments(
        "declare function local:f($n as xs:integer) as xs:integer { let $m := $n - 1 return if ($m ge 0) then local:f($m) else 7 }; local:f(190)",
        "7"
    )]
    [Arguments(
        "declare function local:a($n as xs:integer) as xs:integer { if ($n = 0) then 1 else local:b($n - 1) }; declare function local:b($n as xs:integer) as xs:integer { if ($n = 0) then 2 else local:a($n - 1) }; local:a(190)",
        "1"
    )]
    [Arguments(
        "declare function local:f($n) { typeswitch ($n) case $z as xs:integer return if ($z = 0) then 'done' else local:f($z - 1) default return 'other' }; local:f(190)",
        "done"
    )]
    [Arguments(
        "declare function local:f($n) { let $m := $n - 1 where $n gt 0 return local:f($m) }; count(local:f(190))",
        "0"
    )]
    [Arguments(
        "declare function local:f($n) { if ($n = 0) then local:g() else local:f($n - 1) }; declare function local:g() as xs:double { 1 }; local:f(190) instance of xs:double",
        "true"
    )]
    public async Task TailCall_DeeperThanTheFrameBound_ReturnsTheResult(string query, string expected) =>
        await Assert.That(RunOnSmallStack(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare function local:f($n) { if ($n = 0) then 0 else local:f($n - 1) }; local:f(500)")]
    [Arguments(
        "declare function local:f($n) as xs:decimal { if ($n = 0) then 0 else local:g($n - 1) }; declare function local:g($n) as xs:integer { if ($n = 0) then 0 else local:f($n - 1) cast as xs:integer }; local:f(190)"
    )]
    public async Task TailCall_PastTheDepthOrWithAnotherResultType_IsAnXP0003(string query)
    {
        var (_, code) = RunOnSmallStack(query);
        await Assert.That(code.EndsWith("XP0003", StringComparison.Ordinal)).IsTrue();
    }

    [Test]
    [Arguments("declare function local:f() { local:g() }; declare function local:g() as xs:integer { 'x' }; local:f()")]
    [Arguments(
        "declare function local:f() { local:g('x') }; declare function local:g($a as xs:integer) { $a }; local:f()"
    )]
    public async Task TailCall_WithAValueThatDoesNotConvert_IsAnXPTY0004(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    public async Task TailCall_RestoresTheVariablesOfTheCaller() =>
        await Assert
            .That(
                Run(
                    "declare function local:f($n) { if ($n = 0) then 0 else local:f($n - 1) }; for $n in (5, 6) return (local:f($n), $n)"
                )
            )
            .IsEqualTo(("0 5 0 6", string.Empty));

    [Test]
    public async Task TailCall_ThatFails_LeavesNoParameterBound()
    {
        var program = XQueryCompiler.Compile(
            "declare function local:f($n) { if ($n = 0) then error() else local:f($n - 1) }; local:f(3)"
        );
        using var context = new XPathEvaluationContext();
        _ = Assert.Throws<XPathException>(() => program.Evaluate(context));
        await Assert.That(context.Variables.TryGet(new XPathQName(string.Empty, "n"), out _)).IsFalse();
    }
}
