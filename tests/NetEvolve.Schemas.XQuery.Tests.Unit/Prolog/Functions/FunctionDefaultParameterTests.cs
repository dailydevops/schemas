namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Functions;

using System;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>Default values for the parameters of declared functions (XQuery 4.0 draft, "Function Declaration") and calls with keyword arguments.</summary>
public class FunctionDefaultParameterTests
{
    private static (string Value, string Code) RunAt(
        string query,
        XQueryVersion level,
        Action<XPathEvaluationContext>? configure = null
    )
    {
        var compiled = XQueryCompiler.TryCompile(query, version: level);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            configure?.Invoke(context);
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

    private static (string Value, string Code) Run40(string query, Action<XPathEvaluationContext>? configure = null) =>
        RunAt(query, XQueryVersion.V40, configure);

    private const string Add = "declare function local:add($a, $b := 10) { $a + $b }; ";

    private const string Join =
        "declare function local:join($a as xs:string, $b as xs:integer := 5, $c as xs:string := 'z') as xs:string { concat($a, $b, $c) }; ";

    [Test]
    [Arguments(Add + "local:add(1)", "11")]
    [Arguments(Add + "local:add(1, 2)", "3")]
    [Arguments(Add + "local:add(1, b := 5)", "6")]
    [Arguments(Add + "local:add(b := 5, a := 1)", "6")]
    [Arguments(Add + "local:add(a := 1)", "11")]
    [Arguments(Add + "local:add(a := 1, b := 2)", "3")]
    [Arguments(Join + "local:join('x')", "x5z")]
    [Arguments(Join + "local:join('x', 7)", "x7z")]
    [Arguments(Join + "local:join('x', c := 'y')", "x5y")]
    [Arguments(Join + "local:join(c := 'y', a := 'x', b := 1)", "x1y")]
    [Arguments("declare function local:h($a, $b) { $a - $b }; local:h(b := 1, a := 5)", "4")]
    [Arguments("declare function local:h($a, $b) { $a - $b }; local:h(5, b := 1)", "4")]
    [Arguments(
        "declare function local:n($a := 1, $b := 2) { $a * 10 + $b }; (local:n(), local:n(b := 7), local:n(3))",
        "12 17 32"
    )]
    public async Task Call_WithOmittedPositionalAndKeywordArguments_BindsTheParameters(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Default_IsConvertedToTheDeclaredTypeOfItsParameter() =>
        await Assert
            .That(Run40("declare function local:f($d as xs:double := 1) { $d instance of xs:double }; local:f()"))
            .IsEqualTo(("true", string.Empty));

    [Test]
    public async Task Default_ThatDoesNotMatchItsType_RaisesATypeErrorOnlyWhenOmitted()
    {
        const string Declaration = "declare function local:f($a as xs:integer := 'x') { $a }; ";
        await Assert.That(Run40(Declaration + "local:f()")).IsEqualTo((string.Empty, "XPTY0004"));
        await Assert.That(Run40(Declaration + "local:f(3)")).IsEqualTo(("3", string.Empty));
    }

    [Test]
    public async Task Default_ReadsTheGlobalVariable_NotTheLocalOfTheCaller() =>
        await Assert
            .That(
                Run40(
                    "declare variable $g := 7; declare function local:f($a := $g) { $a }; let $g := 1 return local:f()"
                )
            )
            .IsEqualTo(("7", string.Empty));

    [Test]
    public async Task Default_IsEvaluatedPerCallWithTheFocusOfTheCaller() =>
        await Assert
            .That(Run40("declare function local:f($x := .) { $x }; (10, 20) ! local:f()"))
            .IsEqualTo(("10 20", string.Empty));

    [Test]
    public async Task Default_DoesNotSeeTheEarlierParameters() =>
        await Assert
            .That(Run40("declare function local:f($a, $b := $a) { $b }; local:f(1)"))
            .IsEqualTo((string.Empty, "XPST0008"));

    [Test]
    public async Task Body_SeesAllParametersIncludingTheDefaulted() =>
        await Assert
            .That(Run40("declare function local:f($a, $b := 2) { ($a, $b) }; local:f(1)"))
            .IsEqualTo(("1 2", string.Empty));

    [Test]
    public async Task ArityRange_IsReachedByFunctionLookup() =>
        await Assert
            .That(Run40(Add + "for $n in 0 to 3 return exists(function-lookup(xs:QName('local:add'), $n))"))
            .IsEqualTo(("false true true false", string.Empty));

    [Test]
    [Arguments(Add + "local:add#1(4)", "14")]
    [Arguments(Add + "local:add#2(4, 1)", "5")]
    [Arguments(Add + "let $f := local:add#1 return $f(4)", "14")]
    [Arguments(Add + "function-arity(local:add#1)", "1")]
    [Arguments(Add + "function-lookup(xs:QName('local:add'), 1)(4)", "14")]
    [Arguments(Add + "local:add#3", "")]
    [Arguments(Add + "local:add#0", "")]
    public async Task NamedReference_AndLookup_UseTheAcceptedArity(string query, string expected)
    {
        var outcome = Run40(query);
        await Assert
            .That(outcome)
            .IsEqualTo(string.IsNullOrEmpty(expected) ? (string.Empty, "XPST0017") : (expected, string.Empty));
    }

    [Test]
    [Arguments(Add + "local:add(1, 2, 3)")]
    [Arguments(Add + "local:add()")]
    [Arguments(Add + "local:add(1, c := 3)")]
    [Arguments(Add + "local:add(1, a := 2)")]
    [Arguments(Add + "local:add(b := 2)")]
    public async Task Call_ThatNoArityOrKeywordFits_IsAnUnknownFunction(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPST0017"));

    [Test]
    [Arguments(
        "declare function local:sum($n as xs:integer, $acc as xs:integer := 0) as xs:integer { if ($n = 0) then $acc else local:sum($n - 1, $acc + $n) }; local:sum(100)",
        "5050"
    )]
    [Arguments(
        "declare function local:down($n, $acc := 0) { if ($n = 0) then $acc else local:down($n - 1, acc := $acc + $n) }; local:down(50)",
        "1275"
    )]
    [Arguments(
        "declare function local:fact($n as xs:integer, $acc as xs:integer := 1) as xs:integer { if ($n lt 2) then $acc else local:fact($n - 1, $acc * $n) }; local:fact(10)",
        "3628800"
    )]
    public async Task Recursion_WithDefaults_ReachesItsBaseCase(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "declare function local:a($n, $m := 'd') { $m }; declare function local:b() { local:a(1) }; local:b()",
        "d"
    )]
    [Arguments(
        "declare function local:c($a, $b := 'B', $c := 'C') { concat($a, $b, $c) }; declare function local:d() { local:c('A', c := 'X') }; local:d()",
        "ABX"
    )]
    [Arguments(
        "declare function local:c($a, $b := 'B', $c := 'C') as xs:string { concat($a, $b, $c) }; declare function local:d() as xs:string { local:c('A', c := 'X') }; local:d()",
        "ABX"
    )]
    public async Task TailCall_WithAnOmittedOrSkippedArgument_TakesTheDefault(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Default_ThatCallsItsOwnFunction_IsBoundedByTheRecursionLimit()
    {
        const string Query = "declare function local:f($a := local:f()) { $a }; local:f()";
        var limited = Run40(Query, static context => context.Limits = XPathLimits.Default.WithMaxRecursionDepth(10));
        await Assert.That(limited).IsEqualTo((string.Empty, "XP0003"));
    }

    [Test]
    public async Task Default_ThatSpendsTheWorkBudget_StopsWithTheBudgetError()
    {
        const string Query =
            "declare function local:g($n as xs:integer) as xs:integer { if ($n = 0) then 1 else local:g($n - 1) + local:g($n - 1) }; "
            + "declare function local:f($a := local:g(10)) { $a }; local:f()";
        await Assert
            .That(Run40(Query, static context => context.WorkBudget = new XPathWorkBudget(500)))
            .IsEqualTo((string.Empty, "XP0010"));
        await Assert
            .That(Run40(Query, static context => context.WorkBudget = new XPathWorkBudget(1_000_000)))
            .IsEqualTo(("1024", string.Empty));
    }

    [Test]
    [Arguments("declare function local:f($a := 1, $b) { $a }; 1", "")]
    [Arguments("declare function local:f($a, $a := 1) { $a }; 1", "XQST0039")]
    [Arguments("declare function local:f($a := 1, $a := 2) { $a }; 1", "XQST0039")]
    [Arguments("declare function local:f($a, $b := 1) { $a }; declare function local:f($a) { $a }; 1", "XQST0034")]
    [Arguments("declare function local:f($a) { $a }; declare function local:f($a, $b := 1) { $a }; 1", "XQST0034")]
    [Arguments("declare function local:f($a := 1) { $a }; declare function local:f() { 2 }; 1", "XQST0034")]
    [Arguments("declare function local:f($a, $b := 1) { $a }; declare function local:f($a, $b, $c) { $a }; 1", "")]
    public async Task Declaration_ThatIsNotValid_RaisesTheStaticError(string query, string code) =>
        await Assert.That(Run40(query).Code).IsEqualTo(code);

    [Test]
    public async Task Overloads_OfDisjointRanges_AreCalledByTheirArity() =>
        await Assert
            .That(
                Run40(
                    "declare function local:f($a, $b := 1) { 'two' }; declare function local:f($a, $b, $c) { 'three' }; (local:f(1), local:f(1, 2), local:f(1, 2, 3))"
                )
            )
            .IsEqualTo(("two two three", string.Empty));

    [Test]
    [Arguments(XQueryVersion.V10)]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Syntax_BelowVersion40_IsRejected(XQueryVersion level) =>
        await Assert
            .That(RunAt("declare function local:f($a, $b := 1) { $a }; local:f(1)", level))
            .IsEqualTo((string.Empty, "XPST0003"));

    private const string Mixed = "declare function local:f($a := 1, $b, $c := 3) { $a * 100 + $b * 10 + $c }; ";

    private const string Diff =
        "declare function local:diff($s as xs:integer, $t as xs:integer, $u as xs:integer := 1) as xs:integer { $s - ($t div $u) }; ";

    [Test]
    [Arguments(Mixed + "local:f(4, 5, 6)", "456")]
    [Arguments(Mixed + "local:f(4, 5)", "453")]
    [Arguments(Mixed + "local:f(b := 5)", "153")]
    [Arguments(Mixed + "local:f(b := 5, c := 6)", "156")]
    [Arguments(Mixed + "local:f(c := 6, b := 5, a := 4)", "456")]
    [Arguments(Mixed + "local:f(4, b := 5)", "453")]
    [Arguments(Mixed + "local:f(b := ?)(5)", "153")]
    [Arguments(Mixed + "local:f#2(4, 5)", "453")]
    [Arguments(Mixed + "local:f#3(4, 5, 6)", "456")]
    [Arguments(Mixed + "function-arity(local:f#2)", "2")]
    [Arguments(Mixed + "function-lookup(xs:QName('local:f'), 2)(4, 5)", "453")]
    [Arguments("declare function local:f($a := 1, $b) { }; count(local:f(1, 2))", "0")]
    public async Task OptionalParameterBeforeARequiredOne_IsReachedByTheArityRange(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(Mixed + "local:f(4)")]
    [Arguments(Mixed + "local:f()")]
    [Arguments(Mixed + "local:f#1")]
    [Arguments(Mixed + "local:f#0")]
    [Arguments(Mixed + "local:f#4")]
    [Arguments(Mixed + "local:f(a := 4)")]
    [Arguments(Mixed + "local:f(a := 4, c := 6)")]
    [Arguments(Mixed + "local:f(4, 5, 6, d := 7)")]
    [Arguments(Mixed + "local:f(b := 1, b := 2)")]
    [Arguments(Mixed + "local:f(4, a := 1, b := 2)")]
    public async Task OptionalParameterBeforeARequiredOne_RejectsACallThatLeavesTheRequiredOneOut(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPST0017"));

    [Test]
    public async Task OptionalParameterBeforeARequiredOne_IsOnlyLookedUpWithTheArityRange() =>
        await Assert
            .That(Run40(Mixed + "for $n in 0 to 4 return exists(function-lookup(xs:QName('local:f'), $n))"))
            .IsEqualTo(("false false true true false", string.Empty));

    [Test]
    [Arguments(Diff + "local:diff(s := 12, t := ?)(8)", "4")]
    [Arguments(Diff + "local:diff(s := ?, t := 4)(8)", "4")]
    [Arguments(Diff + "local:diff(t := ?, s := ?)(8, 12)", "4")]
    [Arguments(Diff + "local:diff(?, u := ?, t := ?)(8, 3, 12)", "4")]
    [Arguments(Diff + "local:diff(u := ?, s := 8, t := ?)(3, 12)", "4")]
    [Arguments(Diff + "local:diff(8, t := ?)(4)", "4")]
    [Arguments(Diff + "local:diff(s := 12, t := ?, u := 2)(8)", "8")]
    [Arguments(Diff + "function-arity(local:diff(t := ?, s := ?))", "2")]
    [Arguments(Diff + "function-arity(local:diff(?, u := ?, t := ?))", "3")]
    [Arguments(
        "declare function local:g($a := 1, $b := 2, $c := 3) { $a * 100 + $b * 10 + $c }; (local:g(c := ?, a := 7)(9), local:g(b := ?)(5), local:g(?, c := ?)(4, 6))",
        "729 153 426"
    )]
    public async Task KeywordArguments_WithPlaceholders_MakeAPartialApplication(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task KeywordPlaceholders_TakeTheArgumentsInTheOrderTheyAreWritten() =>
        await Assert
            .That(
                Run40(
                    "declare function local:p($a as xs:string, $b as xs:string) { concat($a, '-', $b) }; "
                        + "(local:p(a := ?, b := ?)('x', 'y'), local:p(b := ?, a := ?)('x', 'y'))"
                )
            )
            .IsEqualTo(("x-y y-x", string.Empty));

    [Test]
    public async Task KeywordPlaceholders_ConvertTheArgumentsToTheTypesOfTheirParameters()
    {
        await Assert.That(Run40(Diff + "local:diff(t := ?, s := ?)('a', 1)")).IsEqualTo((string.Empty, "XPTY0004"));
        await Assert.That(Run40(Diff + "local:diff(t := ?, s := 'a')(1)")).IsEqualTo((string.Empty, "XPTY0004"));
    }

    [Test]
    [Arguments(Diff + "local:diff(s := 1, s := 2, t := 3)")]
    [Arguments(Diff + "local:diff(s := ?, s := ?, t := 3)")]
    [Arguments(Diff + "local:diff(x := ?, s := 1, t := 3)")]
    [Arguments(Diff + "local:diff(s := 1, t := ?, v := 2)")]
    [Arguments(Diff + "local:diff(1, s := ?, t := 3)")]
    [Arguments(Diff + "local:diff(s := ?)")]
    public async Task KeywordArguments_ThatNameAParameterTwiceOrNoneOrLeaveOneOut_AreAnUnknownFunction(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPST0017"));

    [Test]
    [Arguments("declare function local:diff($s, $t) { $s - $t }; local:diff(s := 12, t := ?)", XQueryVersion.V10)]
    [Arguments("declare function local:diff($s, $t) { $s - $t }; local:diff(s := 12, t := ?)", XQueryVersion.V31)]
    [Arguments("declare function local:f($a := 1, $b) { $b }; 1", XQueryVersion.V31)]
    [Arguments("declare function local:f($a, $b) { $b }; local:f(b := 1, a := 2)", XQueryVersion.V31)]
    public async Task KeywordsAndDefaults_BelowVersion40_KeepTheirSyntaxError(string query, XQueryVersion level) =>
        await Assert.That(RunAt(query, level)).IsEqualTo((string.Empty, "XPST0003"));
}
