namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.Window;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// The window clause of the FLWOR expression (XQuery 3.0, section 3.10.4): tumbling and sliding windows, the start and end conditions with their current, positional,
/// previous, and next variables, <c>only end</c>, type declarations, the static errors, and the limits that apply to windows that overlap.
/// </summary>
public class WindowClauseTests
{
    private const string Seven = "(2, 4, 6, 8, 10, 12, 14)";

    [Test]
    [Arguments(
        "for tumbling window $w in "
            + Seven
            + " start at $s when true() only end at $e when $e - $s eq 2 return count($w)",
        "3 3"
    )]
    [Arguments(
        "for tumbling window $w in "
            + Seven
            + " start at $s when true() only end at $e when $e - $s eq 2 return string(avg($w))",
        "4 10"
    )]
    [Arguments(
        "for tumbling window $w in "
            + Seven
            + " start $first at $s when true() only end $last at $e when $e - $s eq 2 return ($first, $last)",
        "2 6 8 12"
    )]
    [Arguments(
        "for tumbling window $w in " + Seven + " start at $s when true() end at $e when $e - $s eq 2 return count($w)",
        "3 3 1"
    )]
    [Arguments("for tumbling window $w in " + Seven + " start at $s when $s mod 3 = 1 return count($w)", "3 3 1")]
    [Arguments("for tumbling window $w in " + Seven + " start $first when $first mod 3 = 0 return count($w)", "3 2")]
    [Arguments("for tumbling window $w in " + Seven + " start $first when $first mod 3 = 0 return $w[1]", "6 12")]
    [Arguments("for tumbling window $w in () start when true() return 1", "")]
    [Arguments("for tumbling window $w in (1) start when true() return count($w)", "1")]
    [Arguments("for tumbling window $w in (1, 2) start when false() return 1", "")]
    [Arguments(
        "for tumbling window $w in (1, 2, 3, 4, 5, 6) start at $s when $s mod 2 = 1 only end at $e when $e mod 3 = 0 return count($w)",
        "3 2"
    )]
    public async Task Tumbling_Windows_NeverOverlap(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "for sliding window $w in "
            + Seven
            + " start at $s when true() only end at $e when $e - $s eq 2 return count($w)",
        "3 3 3 3 3"
    )]
    [Arguments(
        "for sliding window $w in "
            + Seven
            + " start at $s when true() only end at $e when $e - $s eq 2 return string(avg($w))",
        "4 6 8 10 12"
    )]
    [Arguments(
        "for sliding window $w in " + Seven + " start at $s when true() end at $e when $e - $s eq 2 return count($w)",
        "3 3 3 3 3 2 1"
    )]
    [Arguments("for sliding window $w in " + Seven + " start $x when $x mod 4 = 0 end when true() return $w", "4 8 12")]
    [Arguments("for sliding window $w in (1, 2, 3) start when true() end when false() return count($w)", "3 2 1")]
    [Arguments("for sliding window $w in (1, 2, 3) start when true() only end when false() return count($w)", "")]
    [Arguments("for sliding window $w in () start when true() end when true() return 1", "")]
    public async Task Sliding_Windows_MayOverlap(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "for tumbling window $w in (1, 2, 3, 4) start $s previous $p next $n when true() end when true() return ($p, '|', $s, '|', $n, ';')",
        "| 1 | 2 ; 1 | 2 | 3 ; 2 | 3 | 4 ; 3 | 4 | ;"
    )]
    [Arguments(
        "for tumbling window $w in (1, 2, 3, 4) start when true() end $e previous $p next $n when true() return ($p, '|', $e, '|', $n, ';')",
        "| 1 | 2 ; 1 | 2 | 3 ; 2 | 3 | 4 ; 3 | 4 | ;"
    )]
    [Arguments(
        "for tumbling window $w in (10, 20, 30) start $s at $sp when true() end $e at $ep when true() return ($sp, $ep)",
        "1 1 2 2 3 3"
    )]
    [Arguments(
        "for tumbling window $w in (10, 20, 30, 40) start at $sp when $sp = 2 end at $ep when $ep = 3 return ($sp, $ep, count($w))",
        "2 3 2"
    )]
    [Arguments(
        "for tumbling window $w in (1, 2, 3, 4, 5) start $s next $n when $s lt $n end $e next $b when $e gt $b return ($s, $e)",
        "1 5"
    )]
    [Arguments(
        "for tumbling window $w in (1, 3, 2, 4, 3, 5) start $s next $n when $s lt $n end $e next $b when $e gt $b return ($s, $e)",
        "1 3 2 4 3 5"
    )]
    [Arguments(
        "for tumbling window $w in (1, 5, 2) start $s when true() end $e when $e = $s return count($w)",
        "1 1 1"
    )]
    [Arguments(
        "for sliding window $w in (1, 2, 3) start $s when true() end $e when $e = $s + 1 return ($s, $e)",
        "1 2 2 3 3 3"
    )]
    public async Task WindowVariables_AreBoundForTheStartAndTheEndItem(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for tumbling window $w in (1, 2, 3, 4) start $s when true() end when true() return $w", "1 2 3 4")]
    [Arguments(
        "for tumbling window $w as xs:integer+ in (1, 2, 3) start when true() end when false() return $w",
        "1 2 3"
    )]
    [Arguments("for tumbling window $w as item()* in (1, 2) start when true() end when true() return $w", "1 2")]
    [Arguments(
        "for tumbling window $w in (1, 2, 3, 4) start when true() end when true() return for tumbling window $v in $w start when true() end when true() return $v + 1",
        "2 3 4 5"
    )]
    [Arguments(
        "for $i in (1, 2) for tumbling window $w in ($i, $i + 10) start at $p when $p eq 1 return ($i, count($w))",
        "1 2 2 2"
    )]
    [Arguments(
        "for $i in (1, 2) let $j := $i * 2 for sliding window $w in 1 to $j start $s when $s eq 1 end $e when $e eq $j return ($i, $e)",
        "1 2 2 4"
    )]
    [Arguments(
        "for tumbling window $w in (1, 2, 3, 4) start $s when true() end when true() where $s mod 2 eq 0 return $s",
        "2 4"
    )]
    [Arguments(
        "for sliding window $w in (3, 1, 2) start $s when true() end when true() order by $s return $s",
        "1 2 3"
    )]
    [Arguments("for sliding window $w in (3, 1, 2) start when true() end when true() count $c return $c", "1 2 3")]
    [Arguments(
        "for sliding window $w in (3, 1, 2) start $s when true() end when true() group by $k := $s mod 2 return $k",
        "1 0"
    )]
    [Arguments("let $w := 5 for tumbling window $w in (1, 2) start when true() end when true() return $w", "1 2")]
    public async Task Window_IsAClauseOfTheFlwor_WithAnyClauseBeforeAndAfter(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $window in (1, 2) return $window", "1 2")]
    [Arguments("for $tumbling in (1) return $tumbling", "1")]
    [Arguments("for $sliding in (1) return $sliding", "1")]
    [Arguments("for $i in (<start/>, <end/>) return name($i)", "start end")]
    public async Task WindowKeywords_AreStillNames_Elsewhere(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for tumbling window $w in (1) start $s when true() end $s when true() return 1")]
    [Arguments("for tumbling window $w in (1) start $w when true() return 1")]
    [Arguments("for tumbling window $w in (1) start $s at $s when true() return 1")]
    [Arguments("for tumbling window $w in (1) start at $p when true() end at $p when true() return 1")]
    [Arguments("for tumbling window $w in (1) start previous $a next $a when true() return 1")]
    [Arguments("for tumbling window $w in (1) start previous $a when true() end previous $a when true() return 1")]
    [Arguments("for sliding window $w in (1) start $s when true() end $e next $s when true() return 1")]
    [Arguments("for sliding window $w in (1) start $s when true() end $w when true() return 1")]
    [Arguments(
        "for tumbling window $w in (1) start $s at $p previous $q next $n when true() end $e at $p when true() return 1"
    )]
    public async Task DuplicateVariableNames_RaiseXQST0103(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XQST0103");

    [Test]
    public async Task DuplicateVariableNames_AreComparedByTheExpandedName() =>
        await Assert
            .That(
                Run30(
                    "declare namespace p = 'urn:x'; declare namespace q = 'urn:x'; for tumbling window $w in (1) start $p:a when true() end $q:a when true() return 1"
                ).Code
            )
            .IsEqualTo("XQST0103");

    [Test]
    [Arguments("for tumbling window $w in (1) start $s when true() end $e when true() return ($s, $e)", "1 1")]
    [Arguments("for tumbling window $w in (1) start $s when true() return ($w, $s)", "1 1")]
    public async Task DistinctVariableNames_AreAccepted(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for tumbling window $w in (1) start $s when $e eq 1 end $e when true() return 1")]
    [Arguments("for tumbling window $w in (1) start $s when $w eq 1 return 1")]
    [Arguments("for tumbling window $w in (1) start when true() end when count($w) eq 1 return 1")]
    [Arguments("for tumbling window $w in $w start when true() return 1")]
    [Arguments("for tumbling window $w in (1) start $s next $n when true() end $e when true() return $zzz")]
    [Arguments("for tumbling window $w in (1) start when true() return 1, $s")]
    public async Task Scope_OfTheWindowVariables_FollowsTheSpecification(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XPST0008");

    [Test]
    [Arguments("for tumbling window $w in (1, 2) start $s when true() end $e when $s le $e return 1", "1 1")]
    [Arguments(
        "for sliding window $w in (1, 2, 3) start $s when true() end $e when $e ge $s + 1 return count($w)",
        "2 2 1"
    )]
    public async Task Scope_TheEndConditionSeesTheStartVariables(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for sliding window $w in (1) start when true() return 1")]
    [Arguments("for sliding window $w in (1) return 1")]
    [Arguments("for tumbling window $w in (1) return 1")]
    [Arguments("for tumbling window in (1) start when true() return 1")]
    [Arguments("for tumbling $w in (1) start when true() return 1")]
    [Arguments("for window $w in (1) start when true() return 1")]
    [Arguments("for tumbling window $w (1) start when true() return 1")]
    [Arguments("for tumbling window $w in (1) when true() return 1")]
    [Arguments("for tumbling window $w in (1) start when return 1")]
    [Arguments("for tumbling window $w in (1) start $s at when true() return 1")]
    [Arguments("for tumbling window $w in (1) start next $n previous $p when true() return 1")]
    [Arguments("for tumbling window $w in (1) start at $p $s when true() return 1")]
    [Arguments("for tumbling window $w in (1) start when true() only return 1")]
    [Arguments("for tumbling window $w in (1) start when true() only start when true() return 1")]
    [Arguments("for tumbling window $w in (1) start when true() end when true() end when true() return 1")]
    [Arguments("for tumbling window $w in (1) start when true(), $x in (2) return 1")]
    [Arguments("for $a in (1), tumbling window $w in (1) start when true() return 1")]
    [Arguments("for tumbling window $w in (1) allowing empty start when true() return 1")]
    [Arguments("for tumbling window $w at $p in (1) start when true() return 1")]
    public async Task BrokenSyntax_RaisesXPST0003(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("for tumbling window $w in (1) start when true() return 1")]
    [Arguments("for sliding window $w in (1) start when true() end when true() return 1")]
    public async Task Window_UnderVersion10_RaisesXPST0003(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("for tumbling window $w as xs:integer in (1, 2) start when true() end when false() return 1")]
    [Arguments("for tumbling window $w as xs:string+ in (1, 2) start when true() return 1")]
    [Arguments("for sliding window $w as empty-sequence() in (1) start when true() end when true() return 1")]
    public async Task TypeDeclaration_ThatTheWindowDoesNotMatch_RaisesXPTY0004(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("for tumbling window $w in (1, 2) start when (1, 2) return 1")]
    [Arguments("for tumbling window $w in (1, 2) start when true() end when 'a' = 'a' and (1, 2) return 1")]
    public async Task ConditionsWithoutAnEffectiveBooleanValue_RaiseFORG0006(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("FORG0006");

    [Test]
    [Arguments("for tumbling window $w in (1, 2) start when 'x' return count($w)", "1 1")]
    [Arguments("for tumbling window $w in (1, 2) start when 0 return count($w)", "")]
    [Arguments("for tumbling window $w in (1, 2) start when () return count($w)", "")]
    public async Task Conditions_UseTheEffectiveBooleanValue(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Window_EachEvaluationOfACompiledQuery_IsIndependent()
    {
        var compiled = XQueryCompiler.TryCompile(
            "for sliding window $w in (1, 2, 3) start when true() end when true() return count($w)",
            version: XQueryVersion.V30
        );
        using var context = new XPathEvaluationContext();

        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("1 1 1");
        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("1 1 1");
    }

    [Test]
    public async Task Window_AfterTheClause_RestoresTheVariablesItShadowed()
    {
        const string query =
            "let $s := 'outer' return (for tumbling window $w in (1) start $s when true() return $s, $s)";

        await Assert.That(Run30(query)).IsEqualTo(("1 outer", string.Empty));
    }

    [Test]
    public async Task Sliding_WindowBeyondTheSequenceSizeLimit_EndsWithTheLimitError()
    {
        var limits = XPathLimits.Default.WithMaxSequenceSize(3);
        var exceeded = XPathLimitErrors.SequenceSizeExceeded.ToString();

        await Assert
            .That(Code("for sliding window $w in 1 to 3 start at $s when $s eq 1 end when false() return 1", limits))
            .IsEqualTo(string.Empty);
        await Assert
            .That(Code("for sliding window $w in 1 to 4 start at $s when $s eq 1 end when false() return 1", limits))
            .IsEqualTo(exceeded);
        await Assert
            .That(Code("for tumbling window $w in 1 to 4 start at $s when $s eq 1 end when false() return 1", limits))
            .IsEqualTo(exceeded);
    }

    [Test]
    public async Task Sliding_OverlappingWindows_ChargeTheWorkBudgetForEveryItemOfEveryWindow()
    {
        const string small = "for sliding window $w in 1 to 20 start when true() end when false() return 1";
        const string large = "for sliding window $w in 1 to 40 start when true() end when false() return 1";

        // The windows of the second query hold four times the items of the first, so it costs more than twice as much.
        await Assert.That(Used(large)).IsGreaterThan(Used(small) * 2);
    }

    [Test]
    public async Task Sliding_OverlappingWindows_AreBoundedByTheWorkBudget()
    {
        const string query = "for sliding window $w in 1 to 20000 start when true() end when false() return 1";

        await Assert.That(Evaluate(query, 1_000_000)).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded.ToString());
    }

    [Test]
    public async Task Window_WorkBeyondTheBudget_EndsWithTheWorkBudgetError()
    {
        const string query = "for sliding window $w in (1, 2, 3, 4) start when true() end when false() return 1";
        var enough = Used(query);

        await Assert.That(Evaluate(query, enough)).IsEqualTo(string.Empty);
        await Assert.That(Evaluate(query, enough - 1)).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded.ToString());
    }

    [Test]
    public async Task Window_SearchForAnEndThatNeverComes_IsBoundedByTheWorkBudget()
    {
        const string query = "for tumbling window $w in 1 to 20000 start when true() only end when false() return 1";

        await Assert.That(Evaluate(query, 1_000_000)).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded.ToString());
    }

    [Test]
    public void Window_WithACancelledToken_ObservesTheCancellation()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var program = XQueryCompiler
            .TryCompile(
                "for sliding window $w in 1 to 1000 start when true() end when false() return 1",
                version: XQueryVersion.V30
            )
            .Program!;
        using var context = new XPathEvaluationContext { CancellationToken = source.Token };

        _ = Assert.Throws<OperationCanceledException>(() => program.Evaluate(context));
    }

    [Test]
    public void Window_CancelledWhileOverlappingWindowsAreBuilt_ObservesTheCancellation()
    {
        using var source = new CancellationTokenSource();
        var program = XQueryCompiler
            .TryCompile(
                "for sliding window $w in 1 to 20000 start when true() end when false() return 1",
                version: XQueryVersion.V30
            )
            .Program!;
        using var context = new XPathEvaluationContext { CancellationToken = source.Token };
        source.CancelAfter(50);

        _ = Assert.Throws<OperationCanceledException>(() => program.Evaluate(context));
    }

    private static string Code(string query, XPathLimits limits)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V30);
        using var context = new XPathEvaluationContext { Limits = limits };
        try
        {
            _ = compiled.Program!.Evaluate(context);
            return string.Empty;
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code;
        }
    }

    private static long Used(string query)
    {
        var budget = new XPathWorkBudget(long.MaxValue);
        using var context = new XPathEvaluationContext { WorkBudget = budget };
        _ = XQueryCompiler.TryCompile(query, version: XQueryVersion.V30).Program!.Evaluate(context);
        return budget.Used;
    }

    private static string Evaluate(string query, long limit)
    {
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(limit) };
        try
        {
            _ = XQueryCompiler.TryCompile(query, version: XQueryVersion.V30).Program!.Evaluate(context);
            return string.Empty;
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code;
        }
    }

    private static (string Value, string Code) Run30(string query)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V30);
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
}
