namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Variables;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Modules.ModuleFixture;

/// <summary>XQuery 4.0: a variable is in scope in its own initializer; a value that needs itself is XQDY0054.</summary>
public class SelfReferencingVariableTests
{
    private static (string Value, string Code) Run40(string query) => Run(query, null, version: XQueryVersion.V40);

    [Test]
    [Arguments("declare variable $a := $a; true()", "true")]
    [Arguments("declare variable $f := fn() { $f }; function-arity($f())", "0")]
    [Arguments("declare variable $f := fn($x) { if ($x gt 1) then $x + $f($x - 1) else $x }; $f(5)", "15")]
    [Arguments(
        "declare variable $f as function(xs:integer) as xs:integer := function($x as xs:integer) as xs:integer { if ($x lt 0) then $f($x) else $x }; $f(2)",
        "2"
    )]
    [Arguments(
        "declare variable $a := fn($n) { if ($n eq 0) then 'a' else $b($n - 1) }; "
            + "declare variable $b := fn($n) { if ($n eq 0) then 'b' else $a($n - 1) }; $a(3)",
        "b"
    )]
    public async Task FunctionThatReadsItsOwnVariableWhenCalled_IsEvaluated(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare variable $a := $a; $a")]
    [Arguments("declare variable $m := map { 'm': $m }; $m")]
    [Arguments("declare variable $v := (fn() { $v })(); $v")]
    [Arguments("declare variable $v := local:f(); declare function local:f() { $v }; $v")]
    public async Task ValueThatNeedsItself_IsAnXQDY0054(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XQDY0054"));

    [Test]
    [Arguments(
        "declare variable $var := local:func1(); declare function local:func1() { local:func2($var) }; declare function local:func2($arg2) { 1 }; $var",
        "1"
    )]
    [Arguments(
        "declare variable $var := local:func1(); declare function local:func1() { local:func2($var) }; declare function local:func2($arg2) { 1 }; local:func1()",
        "1"
    )]
    [Arguments(
        "declare variable $v := local:f(); declare function local:f() { local:g($v, 5) }; declare function local:g($a, $b) { $b }; $v",
        "5"
    )]
    [Arguments(
        "declare variable $v := local:f(); declare function local:f() { local:g(b := 5, a := $v) }; declare function local:g($a, $b := 2) { $b }; $v",
        "5"
    )]
    [Arguments(
        "declare variable $v := local:f(); declare function local:f() { local:g($v) }; declare function local:g($a, $b := 2) { $b }; $v",
        "2"
    )]
    public async Task PendingVariablePassedToAParameterThatIsNeverRead_IsNotForced(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "declare variable $var := local:func1(); declare function local:func1() { local:func2($var) }; declare function local:func2($arg2) { $arg2 + 1 }; local:func1()"
    )]
    [Arguments(
        "declare variable $v := local:f(); declare function local:f() { local:g($v) }; declare function local:g($a) { (fn() { $a })() }; $v"
    )]
    [Arguments("declare variable $v := local:myFunc(3); declare function local:myFunc($arg) { local:myFunc($v) }; $v")]
    [Arguments(
        "declare variable $v := local:f(); declare function local:f() { local:g($v) }; declare function local:g($a as item()*) { 1 }; $v"
    )]
    [Arguments(
        "declare variable $v := local:f(); declare function local:f() { local:g($v) }; declare function local:g($a) { for $a in (1, 2) return $a, count($a) }; $v"
    )]
    [Arguments(
        "declare variable $v := local:f(); declare function local:f() { local:g($v, 1) }; declare function local:g($a, $b) { try { $a } catch * { $b } }; $v"
    )]
    public async Task PendingVariablePassedToAParameterThatIsRead_IsAnXQDY0054(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XQDY0054"));

    [Test]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task PendingVariablePassedToAParameterThatIsNeverRead_BeforeVersion40_IsAnXQDY0054(
        XQueryVersion version
    ) =>
        await Assert
            .That(
                Run(
                    "declare variable $var := local:func1(); declare function local:func1() { local:func2($var) }; declare function local:func2($arg2) { 1 }; $var",
                    null,
                    version: version
                )
            )
            .IsEqualTo((string.Empty, "XQDY0054"));

    [Test]
    [Arguments("declare variable $f := function() { $f }; 1", XQueryVersion.V30)]
    [Arguments("declare variable $f := function() { $f }; 1", XQueryVersion.V31)]
    public async Task SelfReference_BeforeVersion40_IsAnXPST0008(string query, XQueryVersion version) =>
        await Assert.That(Run(query, null, version: version).Code).IsEqualTo("XPST0008");

    [Test]
    public async Task ClosureInATryTarget_ReadsTheGlobalVariable() =>
        await Assert
            .That(Run40("declare variable $g := 5; try { (fn() { $g + 1 })() } catch * { 0 }"))
            .IsEqualTo(("6", string.Empty));

    [Test]
    public async Task ClosureInAFunctionBody_ReadsTheGlobalAndTheHostVariable()
    {
        var name = new XPathQName(string.Empty, "host");
        var statics = XPathStaticContext.Default.ToBuilder().WithVariable(name).Build();
        var compiled = XQueryCompiler.TryCompile(
            "declare variable $g := 5; declare function local:h() { (fn() { $g + $host })() }; local:h()",
            statics,
            version: XQueryVersion.V40
        );
        using var context = new XPathEvaluationContext();
        context.Variables.Set(name, XdmSequence.Create(XdmItem.FromInteger(2)));

        await Assert.That(compiled.Program!.Evaluate(context)[0].TryGetInteger(out var sum) && sum == 7).IsTrue();
    }
}
