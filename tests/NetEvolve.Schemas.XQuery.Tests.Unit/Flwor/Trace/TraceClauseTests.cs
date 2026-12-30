namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.Trace;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// The <c>trace</c> clause of a FLWOR expression (XQuery 4.0, "Trace Clause"): the value of its expression goes to the trace hook of the host once for each
/// tuple, and the tuple stream is the same as before the clause.
/// </summary>
public class TraceClauseTests
{
    [Test]
    public async Task Trace_CallsTheHookOncePerTupleWithTheValueInStreamOrder()
    {
        var (value, code, traces) = Run("for $i in 1 to 3 trace $i * 10 return $i");

        await Assert.That(value).IsEqualTo("1 2 3");
        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(string.Join("|", traces)).IsEqualTo(":10|:20|:30");
    }

    [Test]
    [Arguments("let $x := 3 trace \"x = \" || $x return $x + 1", "4", "x = 3")]
    [Arguments("for $i in 1 to 1 trace ($i, $i * 10) return $i", "1", "1 10")]
    [Arguments("for $i in 1 to 1 trace () return $i", "1", "")]
    [Arguments("for $i in 1 to 1 trace `i = {$i}` return $i", "1", "i = 1")]
    [Arguments("for $i in 1 to 1 trace $i instance of xs:integer return $i", "1", "true")]
    public async Task Trace_ReportsTheValueOfItsExpression(string query, string expected, string traced)
    {
        var (value, _, traces) = Run(query);

        await Assert.That(value).IsEqualTo(expected);
        await Assert.That(string.Join("|", traces)).IsEqualTo(":" + traced);
    }

    [Test]
    [Arguments("for $i in (3, 1, 2) trace $i return $i", "for $i in (3, 1, 2) return $i", "3,1,2")]
    [Arguments(
        "for $i in (3, 1, 2) trace $i order by $i return $i",
        "for $i in (3, 1, 2) order by $i return $i",
        "3,1,2"
    )]
    [Arguments(
        "for $i in (3, 1, 2) order by $i trace $i return $i",
        "for $i in (3, 1, 2) order by $i return $i",
        "1,2,3"
    )]
    [Arguments(
        "for $i in 1 to 6 where $i mod 2 eq 0 trace $i return $i",
        "for $i in 1 to 6 where $i mod 2 eq 0 return $i",
        "2,4,6"
    )]
    [Arguments(
        "for $i in 1 to 6 trace $i where $i mod 2 eq 0 return $i",
        "for $i in 1 to 6 where $i mod 2 eq 0 return $i",
        "1,2,3,4,5,6"
    )]
    [Arguments("for $i in 1 to 6 while $i lt 3 trace $i return $i", "for $i in 1 to 6 while $i lt 3 return $i", "1,2")]
    [Arguments(
        "for $i in 1 to 6 trace $i while $i lt 3 return $i",
        "for $i in 1 to 6 while $i lt 3 return $i",
        "1,2,3"
    )]
    [Arguments(
        "for $i in (1, 2, 3, 4) group by $k := $i mod 2 trace $k return $k",
        "for $i in (1, 2, 3, 4) group by $k := $i mod 2 return $k",
        "1,0"
    )]
    [Arguments(
        "for $a in 1 to 2 for $b in 1 to 2 trace $a * 10 + $b return $b",
        "for $a in 1 to 2 for $b in 1 to 2 return $b",
        "11,12,21,22"
    )]
    [Arguments(
        "for $i in 1 to 2 trace $i count $c trace $c return $i",
        "for $i in 1 to 2 count $c return $i",
        "1,1,2,2"
    )]
    [Arguments(
        "let $x := 3, $y := 4 trace \"x = \" || $x trace \"y = \" || $y return $x + $y",
        "let $x := 3, $y := 4 return $x + $y",
        "x = 3,y = 4"
    )]
    [Arguments("for $i in () trace $i return $i", "for $i in () return $i", "")]
    [Arguments(
        "for tumbling window $w in (1, 2, 3, 4) start at $s when $s mod 2 eq 1 trace sum($w) return count($w)",
        "for tumbling window $w in (1, 2, 3, 4) start at $s when $s mod 2 eq 1 return count($w)",
        "3,7"
    )]
    [Arguments("for member $m in [1, 2] trace $m return $m", "for member $m in [1, 2] return $m", "1,2")]
    public async Task Trace_LeavesTheTupleStreamUnchanged(string query, string withoutTheClause, string traced)
    {
        var (value, code, traces) = Run(query);

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(value).IsEqualTo(Run(withoutTheClause).Value);
        await Assert.That(string.Join(",", traces.Select(static t => t[1..]))).IsEqualTo(traced);
    }

    [Test]
    public async Task Trace_WithoutAHook_RunsTheQuery()
    {
        var compiled = XQueryCompiler.TryCompile("for $i in 1 to 3 trace $i return $i", version: XQueryVersion.V40);
        using var context = new XPathEvaluationContext();

        await Assert.That(context.Host.Trace).IsNull();
        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("1 2 3");
    }

    [Test]
    public async Task Trace_EachEvaluationOfACompiledQueryCallsTheHookAgain()
    {
        var calls = 0;
        var compiled = XQueryCompiler.TryCompile("for $i in 1 to 2 trace $i return $i", version: XQueryVersion.V40);
        using var context = new XPathEvaluationContext();
        context.Host.Trace = (_, _) => calls++;

        _ = compiled.Program!.Evaluate(context);
        _ = compiled.Program!.Evaluate(context);

        await Assert.That(calls).IsEqualTo(4);
    }

    [Test]
    public async Task Trace_AThrowingHook_IsAHostErrorThatEndsTheQuery()
    {
        var calls = 0;
        var compiled = XQueryCompiler.TryCompile("for $i in 1 to 3 trace $i return $i", version: XQueryVersion.V40);
        using var context = new XPathEvaluationContext();
        context.Host.Trace = (_, _) =>
        {
            calls++;
            throw new InvalidOperationException("host failure");
        };

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
        {
            _ = compiled.Program!.Evaluate(context);
            return Task.CompletedTask;
        });

        await Assert.That(thrown!.Message).IsEqualTo("host failure");
        await Assert.That(calls).IsEqualTo(1);
    }

    [Test]
    [Arguments("for $i in 1 to 2 trace error() return $i", "FOER0000")]
    [Arguments("for $i in 1 to 2 trace 1 idiv 0 return $i", "FOAR0001")]
    [Arguments("for $i in 1 to 2 trace xs:integer('x') return $i", "FORG0001")]
    public async Task Trace_ADynamicErrorOfItsExpression_IsReportedToTheHookAndDoesNotFailTheFlwor(
        string query,
        string code
    )
    {
        var (value, failure, traces) = Run(query);

        await Assert.That(failure).IsEqualTo(string.Empty);
        await Assert.That(value).IsEqualTo("1 2");

        // One report for each tuple: the label starts with the code of the error, and the value is empty.
        await Assert.That(traces.Count).IsEqualTo(2);
        foreach (var trace in traces)
        {
            await Assert.That(trace.StartsWith(code + ":", StringComparison.Ordinal)).IsTrue();
            await Assert.That(trace.EndsWith(':')).IsTrue();
        }
    }

    [Test]
    public async Task Trace_ADynamicErrorWithAThrowingHook_IsAHostError()
    {
        var compiled = XQueryCompiler.TryCompile(
            "for $i in 1 to 2 trace 1 idiv 0 return $i",
            version: XQueryVersion.V40
        );
        using var context = new XPathEvaluationContext();
        context.Host.Trace = (_, _) => throw new InvalidOperationException("host failure");

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
        {
            _ = compiled.Program!.Evaluate(context);
            return Task.CompletedTask;
        });

        await Assert.That(thrown!.Message).IsEqualTo("host failure");
    }

    [Test]
    public async Task Trace_ADynamicErrorWithoutAHook_IsIgnored() =>
        await Assert.That(RunWithoutHook("for $i in 1 to 2 trace 1 idiv 0 return $i")).IsEqualTo("1 2");

    [Test]
    public async Task Trace_AnUnknownVariable_IsAStaticError() =>
        await Assert.That(Run("for $i in 1 to 2 trace $unknown return $i").Code).IsEqualTo("XPST0008");

    [Test]
    [Arguments("trace 'message' return 42")]
    [Arguments("let $x := 3, $y := 4 trace 'x = ', $x return $x + $y")]
    [Arguments("for $i in (1) trace return $i")]
    [Arguments("for $i in (1) trace_ $i return $i")]
    public async Task Trace_BrokenSyntax_RaisesXPST0003(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("for $i in (1) trace $i return $i")]
    [Arguments("let $x := 1 trace $x return $x")]
    public async Task Trace_UnderEarlierVersions_IsASyntaxError(string query)
    {
        await Assert.That(Run(query, XQueryVersion.V10).Code).IsEqualTo("XPST0003");
        await Assert.That(Run(query, XQueryVersion.V30).Code).IsEqualTo("XPST0003");
        await Assert.That(Run(query, XQueryVersion.V31).Code).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("let $trace := 1 return $trace", "1")]
    [Arguments("for $trace in (1, 2) return $trace", "1 2")]
    [Arguments("string(<a><trace>7</trace></a>/trace)", "7")]
    [Arguments("for $i in (1, 2) return trace($i, 'label')", "1 2")]
    public async Task Trace_AsAName_IsStillAName(string query, string expected) =>
        await Assert.That(Run(query).Value).IsEqualTo(expected);

    [Test]
    public async Task Trace_FunctionCallWithALabel_StillReportsTheLabel()
    {
        var (_, _, traces) = Run("for $i in (1) return trace($i, 'label')");

        await Assert.That(string.Join("|", traces)).IsEqualTo("label:1");
    }

    private static string RunWithoutHook(string query)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V40);
        using var context = new XPathEvaluationContext();
        return Render(compiled.Program!.Evaluate(context));
    }

    private static (string Value, string Code, List<string> Traces) Run(
        string query,
        XQueryVersion level = XQueryVersion.V40
    )
    {
        var traces = new List<string>();
        var compiled = XQueryCompiler.TryCompile(query, version: level);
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
