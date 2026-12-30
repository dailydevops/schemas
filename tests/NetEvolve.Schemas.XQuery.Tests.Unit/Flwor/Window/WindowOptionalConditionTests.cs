namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.Window;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// The conditions of the window clause under XQuery 4.0 ("Window Clause"): the <c>start</c> clause is optional, and so is the <see langword="when"/> of a condition; an absent
/// <c>start</c> clause and an absent <see langword="when"/> both stand for <c>true()</c>, and an absent start clause binds no variables.
/// </summary>
public class WindowOptionalConditionTests
{
    [Test]
    [Arguments("for tumbling window $w in 1 to 2 return sum($w)", "1 2")]
    [Arguments("for tumbling window $w in () return sum($w)", "")]
    [Arguments("for tumbling window $w in 1 to 4 end $e when $e = 3 return sum($w)", "6 4")]
    [Arguments("for tumbling window $w in 1 to 4 only end $e when $e = 3 return sum($w)", "6")]
    [Arguments("for tumbling window $w in 1 to 6 end at $e when $e mod 2 eq 0 return count($w)", "2 2 2")]
    [Arguments("for tumbling window $w in 1 to 6 end at $e when $e mod 3 eq 0 return sum($w)", "6 15")]
    [Arguments("for tumbling window $w in 1 to 5 only end at $e when $e mod 3 eq 0 return sum($w)", "6")]
    [Arguments("for tumbling window $w in 1 to 3 only end when false() return 1", "")]
    [Arguments("for tumbling window $w in 1 to 3 end when false() return count($w)", "3")]
    [Arguments("for tumbling window $w in 1 to 2 end return sum($w)", "1 2")]
    [Arguments("for tumbling window $w in 1 to 2 only end return sum($w)", "1 2")]
    public async Task Tumbling_WithoutAStartClause_StartsAtTheFirstItemAndAfterEachEnd(string query, string expected) =>
        await Assert.That(RunAt(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for sliding window $w in 1 to 4 end $e when $e = 3 return sum($w)", "6 5 3 4")]
    [Arguments("for sliding window $w in 1 to 4 only end $e when $e = 3 return sum($w)", "6 5 3")]
    [Arguments("for sliding window $w in 1 to 5 end at $e when $e mod 2 eq 0 return count($w)", "2 1 2 1 1")]
    [Arguments("for sliding window $w in 1 to 5 only end at $e when $e mod 2 eq 0 return count($w)", "2 1 2 1")]
    [Arguments("for sliding window $w in 1 to 2 end return sum($w)", "1 2")]
    [Arguments("for sliding window $w in 1 to 2 only end return sum($w)", "1 2")]
    [Arguments("for sliding window $w in 1 to 3 end when false() return count($w)", "3 2 1")]
    [Arguments("for sliding window $w in 1 to 3 only end when false() return count($w)", "")]
    [Arguments("for sliding window $w in () end return 1", "")]
    public async Task Sliding_WithoutAStartClause_StartsAtEveryItem(string query, string expected) =>
        await Assert.That(RunAt(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for tumbling window $w in 1 to 2 start return sum($w)", "1 2")]
    [Arguments("for tumbling window $w in 1 to 2 start end return sum($w)", "1 2")]
    [Arguments("for tumbling window $w in 1 to 2 start only end return sum($w)", "1 2")]
    [Arguments("for tumbling window $w in 1 to 2 start when true() end return sum($w)", "1 2")]
    [Arguments("for tumbling window $w in 1 to 2 start end when true() return sum($w)", "1 2")]
    [Arguments("for tumbling window $w in 1 to 2 start only end when true() return sum($w)", "1 2")]
    [Arguments("for tumbling window $w in 1 to 6 start at $s when $s mod 3 eq 1 end return sum($w)", "1 4")]
    [Arguments("for tumbling window $w in 1 to 6 start at $s when $s mod 3 eq 1 end when false() return sum($w)", "21")]
    [Arguments(
        "for tumbling window $w in 1 to 6 start at $s when $s mod 3 eq 1 only end when false() return sum($w)",
        ""
    )]
    [Arguments("for sliding window $w in 1 to 2 start end return sum($w)", "1 2")]
    [Arguments("for sliding window $w in 1 to 2 start only end return sum($w)", "1 2")]
    [Arguments("for sliding window $w in 1 to 2 start when true() end return sum($w)", "1 2")]
    [Arguments("for sliding window $w in 1 to 2 start end when true() return sum($w)", "1 2")]
    [Arguments("for sliding window $w in 1 to 2 start only end when true() return sum($w)", "1 2")]
    [Arguments("for sliding window $w in 1 to 3 start at $s when $s ne 2 end return sum($w)", "1 3")]
    public async Task Windows_WithoutAWhenExpression_TakeTrue(string query, string expected) =>
        await Assert.That(RunAt(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for tumbling window $w in 1 to 5 start $s at $p return ($s, $p)", "1 1 2 2 3 3 4 4 5 5")]
    [Arguments(
        "for tumbling window $w in 1 to 3 start previous $b next $n return (count($b), count($n))",
        "0 1 1 1 1 0"
    )]
    [Arguments(
        "for tumbling window $w in 1 to 2 start $s at $sa previous $sp next $sn end $e at $ea previous $ep next $en return ($sa, $ea)",
        "1 1 2 2"
    )]
    [Arguments("for sliding window $w in 1 to 3 start $s end $e when $e - $s eq 1 return ($s, $e)", "1 2 2 3 3 3")]
    [Arguments(
        "for sliding window $w in 1 to 3 start $s at $p only end $e when $e - $s eq 1 return ($p, $e)",
        "1 2 2 3"
    )]
    [Arguments(
        "for tumbling window $w in 1 to 4 end $e at $p when $e mod 2 eq 0 return ($e, $p, count($w))",
        "2 2 2 4 4 2"
    )]
    [Arguments(
        "for tumbling window $w in 1 to 4 end previous $b next $n when $n = 3 return (count($b), sum($w))",
        "1 3 1 7"
    )]
    public async Task Windows_BindTheVariablesOfThePresentConditions(string query, string expected) =>
        await Assert.That(RunAt(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "for tumbling window $w in 1 to 6 end at $e when $e mod 2 eq 0 where sum($w) gt 3 return sum($w)",
        "7 11"
    )]
    [Arguments("for sliding window $w in 1 to 4 end $e when $e = 3 count $c return ($c, sum($w))", "1 6 2 5 3 3 4 4")]
    [Arguments("for sliding window $w in 1 to 4 end $e when $e = 3 while sum($w) gt 3 return sum($w)", "6 5")]
    [Arguments(
        "for $i in (10, 20) for tumbling window $w in 1 to 3 end at $e when $e eq 2 return $i + sum($w)",
        "13 13 23 23"
    )]
    public async Task Windows_WithoutAStartClause_CombineWithTheOtherClauses(string query, string expected) =>
        await Assert.That(RunAt(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Windows_WithoutAStartClause_TheSourceMayBeAPathNamedStartOrEnd() =>
        await Assert
            .That(RunAt("for tumbling window $w in <r><start>1</start><end>2</end></r>/start end return count($w)"))
            .IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments("for sliding window $w in 1 to 2 return sum($w)")]
    [Arguments("for sliding window $w in 1 to 2 start return sum($w)")]
    [Arguments("for sliding window $w in 1 to 2 start when true() return sum($w)")]
    [Arguments("for tumbling window $w in 1 to 2 only return sum($w)")]
    [Arguments("for tumbling window $w in 1 to 2 start only return sum($w)")]
    [Arguments("for tumbling window $w in 1 to 2 when true() return sum($w)")]
    [Arguments("for tumbling window $w in 1 to 2 start when return sum($w)")]
    [Arguments("for tumbling window $w in 1 to 2 start end when return sum($w)")]
    public async Task Windows_BrokenConditions_RaiseXPST0003(string query) =>
        await Assert.That(RunAt(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("for tumbling window $w in 1 to 2 return sum($w)")]
    [Arguments("for tumbling window $w in 1 to 2 end when true() return sum($w)")]
    [Arguments("for tumbling window $w in 1 to 2 start return sum($w)")]
    [Arguments("for tumbling window $w in 1 to 2 start at $s return sum($w)")]
    [Arguments("for tumbling window $w in 1 to 2 start when true() end return sum($w)")]
    [Arguments("for sliding window $w in 1 to 2 start when true() end return sum($w)")]
    [Arguments("for sliding window $w in 1 to 2 end when true() return sum($w)")]
    public async Task Windows_UnderEarlierVersions_KeepTheRequiredClausesAndWhen(string query)
    {
        await Assert.That(RunAt(query, XQueryVersion.V30).Code).IsEqualTo("XPST0003");
        await Assert.That(RunAt(query, XQueryVersion.V31).Code).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("for tumbling window $w in 1 to 2 start $a end $a return 1")]
    [Arguments("for sliding window $w in 1 to 2 start $a at $a end return 1")]
    [Arguments("for tumbling window $w in 1 to 2 end $w return 1")]
    public async Task Windows_DuplicateVariableNames_RaiseXQST0103(string query) =>
        await Assert.That(RunAt(query).Code).IsEqualTo("XQST0103");

    [Test]
    public async Task Windows_AbsentConditions_StillCheckTheTypeDeclaration()
    {
        await Assert
            .That(RunAt("for tumbling window $w as xs:integer+ in 1 to 3 end when false() return count($w)"))
            .IsEqualTo(("3", string.Empty));
        await Assert
            .That(RunAt("for tumbling window $w as xs:string+ in 1 to 3 return count($w)").Code)
            .IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Windows_EachEvaluationOfACompiledQuery_IsIndependent()
    {
        var compiled = XQueryCompiler.TryCompile(
            "for sliding window $w in 1 to 4 end $e when $e = 3 return sum($w)",
            version: XQueryVersion.V40
        );
        using var context = new XPathEvaluationContext();

        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("6 5 3 4");
        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("6 5 3 4");
    }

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
}
