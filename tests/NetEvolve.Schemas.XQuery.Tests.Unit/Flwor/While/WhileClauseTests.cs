#pragma warning disable CA1716 // Folder-mandated namespace (NE0002) collides with the VB keyword
namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.While;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// The <see langword="while"/> clause of a FLWOR expression (XQuery 4.0, "While Clause"): the first tuple whose condition is false and every tuple after it
/// leave the stream, and the clauses before it are not run for tuples past that one.
/// </summary>
public class WhileClauseTests
{
    [Test]
    [Arguments("for $i in 1 to 6 while $i lt 4 return $i", "1 2 3")]
    [Arguments("for $i in (1, 2, 5, 3, 1) while $i lt 4 return $i", "1 2")]
    [Arguments("for $i in (1, 2) while true() return $i", "1 2")]
    [Arguments("for $i in (1, 2) while false() return $i", "")]
    [Arguments("for $i in () while true() return $i", "")]
    [Arguments("for $i in 1 to 6 while $i lt 4 while $i lt 2 return $i", "1")]
    [Arguments("for $i in 1 to 10 where $i mod 2 eq 0 while $i lt 7 return $i", "2 4 6")]
    [Arguments("for $i in 1 to 10 while $i lt 7 where $i mod 2 eq 0 return $i", "2 4 6")]
    [Arguments("for $x in 1 to 10 count $c while $c le 3 return $x", "1 2 3")]
    [Arguments("for $i in 1 to 6 let $d := $i * 2 while $d lt 8 return $d", "2 4 6")]
    [Arguments("for $i at $p in (5, 6, 7) while $p lt 3 return $i", "5 6")]
    [Arguments("let $v := 1 while $v eq 1 return $v", "1")]
    [Arguments("let $v := 1 while $v eq 2 return $v", "")]
    [Arguments("for $a in 1 to 3 for $b in 1 to 3 while $a * $b lt 4 return $a * 10 + $b", "11 12 13 21")]
    [Arguments("for $a in 1 to 3 while $a lt 3 for $b in 1 to 2 return $a * 10 + $b", "11 12 21 22")]
    [Arguments("for $a in 1 to 3 for $b in 1 to 2 while $a lt 2 return $a * 10 + $b", "11 12")]
    [Arguments("for $i in 1 to 3 return (for $j in 1 to 3 while $j lt 2 return $j)", "1 1 1")]
    [Arguments("let $i := 'outer' return (for $i in 1 to 3 while $i lt 2 return $i, $i)", "1 outer")]
    [Arguments("for $i in 1 to 4 return (for $j in 1 to 4 while $j lt $i return $j)", "1 1 2 1 2 3")]
    public async Task While_EndsTheTupleStreamAtTheFirstFalseCondition(string query, string expected) =>
        await Assert.That(RunAt(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for member $m in [1, 2, 3, 4] while $m lt 3 return $m", "1 2")]
    [Arguments("for $i in (10, 20), member $m in [1, 2, 3] while $m lt 3 return $i + $m", "11 12")]
    [Arguments("for key $k value $v in map { 1: 'a' } while $k lt 2 return $v", "a")]
    [Arguments("for value $v in map { 1: 'a' } while $v eq 'b' return $v", "")]
    [Arguments(
        "for tumbling window $w in (1, 2, 3, 4, 5, 6) start at $s when $s mod 2 eq 1 only end at $e when $e mod 2 eq 0 while sum($w) lt 8 return sum($w)",
        "3 7"
    )]
    [Arguments(
        "for sliding window $w in 1 to 5 start at $s when true() only end at $e when $e - $s eq 1 while $s lt 3 return sum($w)",
        "3 5"
    )]
    [Arguments("for $i in 1 to 3 for member $m in [1, 2, 3] while $i * $m lt 3 return $i * $m", "1 2")]
    public async Task While_EndsTheStreamOfEveryKindOfBindingClause(string query, string expected) =>
        await Assert.That(RunAt(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i in (3, 1, 2, 5, 4) order by $i while $i lt 4 return $i", "1 2 3")]
    [Arguments("for $i in (3, 1, 5, 2) while $i lt 4 order by $i return $i", "1 3")]
    [Arguments("for $i in (3, 1, 2, 5, 4) order by $i descending while $i gt 3 return $i", "5 4")]
    [Arguments("for $i in (3, 1, 2, 5, 4) order by $i while $i lt 4 order by $i descending return $i", "3 2 1")]
    [Arguments("for $i in (3, 1, 2, 5, 4) order by $i while $i lt 4 count $c return ($i, $c)", "1 1 2 2 3 3")]
    [Arguments("for $i in (1, 2, 3, 4, 5, 6) group by $k := $i mod 3 while $k ne 2 return $k", "1")]
    [Arguments("for $i in (1, 2, 3, 4, 5, 6) group by $k := $i mod 3 while $k ne 0 return count($i)", "2 2")]
    [Arguments("for $i in (1, 1, 2, 3, 1) while $i lt 3 group by $k := $i return count($i)", "2 1")]
    [Arguments("for $i in (1, 2, 3, 4) group by $k := $i mod 2 order by $k descending while $k gt 0 return $k", "1")]
    public async Task While_PlacedAfterOrBeforeABufferingClause_CutsTheBufferedStream(string query, string expected) =>
        await Assert.That(RunAt(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i in 1 to 10 let $t := trace($i, 'p') while $i lt 3 return $i", 3)]
    [Arguments("for $i in 1 to 10 let $t := trace($i, 'p') while $i lt 1 return $i", 1)]
    [Arguments("for $i in 1 to 10 let $t := trace($i, 'p') while true() return $i", 10)]
    [Arguments("for $i in 1 to 10 let $t := trace($i, 'p') while $i lt 3 let $u := trace($i, 'q') return $i", 3 + 2)]
    [Arguments("for $a in 1 to 3 for $b in 1 to 3 let $t := trace($b, 'p') while $a * $b lt 4 return $a", 5)]
    [Arguments("for member $m in [1, 2, 3, 4, 5] let $t := trace($m, 'p') while $m lt 3 return $m", 3)]
    [Arguments("for $i in (1, 2, 3, 4, 5) order by $i let $t := trace($i, 'p') while $i lt 3 return $i", 3)]
    [Arguments("for $i in (1, 2, 3, 4, 5) group by $k := $i mod 4 let $t := trace($k, 'p') while $k lt 2 return $k", 2)]
    [Arguments("for $i in 1 to 10 while trace($i lt 4, 'w') return $i", 4)]
    [Arguments("for $i in (5, 4, 3, 2, 1) order by $i while trace($i lt 4, 'w') return $i", 4)]
    public async Task While_DoesNotRunTheClausesBeforeItPastTheEndTuple(string query, int calls)
    {
        var (_, code, traces) = RunTraced(query);

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(traces.Count).IsEqualTo(calls);
    }

    [Test]
    public async Task While_ReadsNoMoreOfARangeThanItsEndTuple() =>
        // 10^15 tuples would exhaust any budget, and a range is counted through, so only a stop that reaches the loop itself ends the query.
        await Assert
            .That(RunWithBudget("for $i in 1 to 1000000000000000 while $i lt 4 return $i", 1_000))
            .IsEqualTo(("1 2 3", string.Empty));

    [Test]
    public async Task While_ChargesTheWorkBudgetForEvaluatedTuplesOnly()
    {
        const string Query = "for $i in 1 to 100000 while $i lt 10 return $i";

        await Assert.That(RunWithBudget(Query, 1_000)).IsEqualTo(("1 2 3 4 5 6 7 8 9", string.Empty));

        // A where clause reads every tuple, so the same bound fails for it.
        await Assert
            .That(RunWithBudget("for $i in 1 to 100000 where $i lt 10 return $i", 1_000).Code)
            .IsEqualTo(XPathLimitErrors.WorkBudgetExceeded.ToString());

        // The cost grows with the tuples evaluated, not with the size of the binding sequence.
        await Assert
            .That(Used("for $i in 1 to 100000 while $i lt 10 return $i"))
            .IsEqualTo(Used("for $i in 1 to 100 while $i lt 10 return $i"));
    }

    [Test]
    public async Task While_EachEvaluationOfACompiledQueryStartsAnew()
    {
        var compiled = XQueryCompiler.TryCompile(
            "for $i in 1 to 5 while $i lt 3 return $i",
            version: XQueryVersion.V40
        );
        using var context = new XPathEvaluationContext();

        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("1 2");
        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("1 2");
    }

    [Test]
    [Arguments("for $i in (1, 2) while () return $i", "")]
    [Arguments("for $i in (1, 2) while 'a' return $i", "1 2")]
    [Arguments("for $i in (1, 2) while '' return $i", "")]
    [Arguments("for $i in (1, 2) while 0 return $i", "")]
    [Arguments("for $i in (1, 2) while (<a/>, <b/>) return $i", "1 2")]
    public async Task While_UsesTheEffectiveBooleanValue(string query, string expected) =>
        await Assert.That(RunAt(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i in (1, 2) while (1, 2) return $i", "FORG0006")]
    [Arguments("for $i in (1, 2) while (true(), false()) return $i", "FORG0006")]
    [Arguments("for $i in (1, 2) while xs:date('2020-01-01') return $i", "FORG0006")]
    [Arguments("for $i in (1, 2) while error() return $i", "FOER0000")]
    [Arguments("for $i in (1, 2) while $undefined return $i", "XPST0008")]
    public async Task While_RaisesTheErrorsOfTheEffectiveBooleanValue(string query, string code) =>
        await Assert.That(RunAt(query).Code).IsEqualTo(code);

    [Test]
    public async Task While_ErrorInATupleAfterTheEndTuple_IsNeverRaised()
    {
        await Assert
            .That(RunAt("for $i in (1, 2, 0) let $x := 1 div $i while $i lt 2 return $x"))
            .IsEqualTo(("1", string.Empty));
        await Assert.That(RunAt("for $i in (1, 2, 0) let $x := 1 div $i return $x").Code).IsEqualTo("FOAR0001");
    }

    [Test]
    [Arguments("for $i in (1) while true(), true() return $i")]
    [Arguments("for $i in (1) while_ true() return $i")]
    [Arguments("for $i in (1) while return $i")]
    [Arguments("while true() return 1")]
    [Arguments("for $i in (1) while true() while return $i")]
    public async Task While_BrokenSyntax_RaisesXPST0003(string query) =>
        await Assert.That(RunAt(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("for $i in (1) while true() return $i")]
    [Arguments("let $x := 1 while true() return $x")]
    public async Task While_UnderEarlierVersions_IsASyntaxError(string query)
    {
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");
        await Assert.That(RunAt(query, XQueryVersion.V30).Code).IsEqualTo("XPST0003");
        await Assert.That(RunAt(query, XQueryVersion.V31).Code).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("let $while := 1 return $while", "1")]
    [Arguments("for $while in (1, 2) return $while", "1 2")]
    [Arguments("string(<a><while>7</while></a>/while)", "7")]
    [Arguments("for $i in (<while>1</while>, <while>2</while>) return string($i)", "1 2")]
    public async Task While_AsAName_IsStillAName(string query, string expected) =>
        await Assert.That(RunAt(query)).IsEqualTo((expected, string.Empty));

    private static (string Value, string Code) RunAt(string query, XQueryVersion level = XQueryVersion.V40)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: level);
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
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    private static long Used(string query)
    {
        var budget = new XPathWorkBudget(long.MaxValue);
        using var context = new XPathEvaluationContext { WorkBudget = budget };
        _ = XQueryCompiler.TryCompile(query, version: XQueryVersion.V40).Program!.Evaluate(context);
        return budget.Used;
    }

    private static (string Value, string Code) RunWithBudget(string query, long budget)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V40);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(budget) };
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    // The calls of fn:trace are the probe for the tuples a clause ran for: it has no effect on the result.
    private static (string Value, string Code, List<string> Traces) RunTraced(string query)
    {
        var traces = new List<string>();
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V40);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code, traces);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            context.Host.Trace = (label, value) => traces.Add(label + ":" + Render(value));
            return (Render(compiled.Program!.Evaluate(context)), string.Empty, traces);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code, traces);
        }
    }
}
