namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.GroupBy;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// The <c>group by</c> clause of the FLWOR expression (XQuery 3.0, section 3.10.7): the grouping specs, the equality of keys (<c>NaN</c>, the empty key, untyped
/// values, collations), the order of the groups, the rebinding of the other variables, the errors, and the limits that apply while the tuples are buffered.
/// </summary>
public class GroupByTests
{
    private const string CaseInsensitive =
        "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";

    [Test]
    [Arguments("for $i in (1, 2, 1, 3, 2) group by $k := $i return $k", "1 2 3")]
    [Arguments("for $i in (1, 2, 1, 3, 2) group by $k := $i return count($i)", "2 2 1")]
    [Arguments("for $i in (3, 1, 3, 2, 1) group by $k := $i return $k", "3 1 2")]
    [Arguments("for $i in () group by $k := $i return $k", "")]
    [Arguments("for $i in (7) group by $k := $i return ($k, $i)", "7 7")]
    [Arguments("for $i in 1 to 6 group by $k := $i mod 3 return $k", "1 2 0")]
    [Arguments(
        "for $i in 1 to 6 group by $k := $i mod 3 return string-join(for $x in $i return string($x), '+')",
        "1+4 2+5 3+6"
    )]
    [Arguments("for $s in ('a', 'b', 'a') group by $k := $s return concat($k, count($s))", "a2 b1")]
    [Arguments("for $i in 1 to 4 group by $k := true() return count($i)", "4")]
    public async Task GroupBy_SingleKey_GroupsTheTuplesInTheOrderOfTheFirstAppearance(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i in (1, 2, 1) let $v := $i * 10 group by $k := $i return ($k, $v)", "1 10 10 2 20")]
    [Arguments("for $i at $p in ('a', 'b', 'a') group by $k := $i return ($k, $p)", "a 1 3 b 2")]
    [Arguments("for $a in (1, 2) for $b in (1, 2) group by $k := $a return ($k, $b)", "1 1 2 2 1 2")]
    [Arguments("for $i in (1, 2, 1) count $c group by $k := $i return ($k, $c)", "1 1 3 2 2")]
    [Arguments("for $i in (1, 2, 3) let $e := () group by $k := $i mod 2 return count($e)", "0 0")]
    [Arguments("for $i in (1, 2, 1) group by $k := $i return count($k)", "1 1")]
    public async Task GroupBy_NonGroupingVariables_AreRebound_ToTheConcatenationInTupleOrder(
        string query,
        string expected
    ) => await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i in (1, 2, 1, 2) group by $i return ($i, count($i))", "1 1 2 1")]
    [Arguments("for $i in (1, 2, 1) let $x := $i * 2 group by $i return ($i, $x)", "1 2 2 2 4")]
    [Arguments("let $k := 5 for $i in (1, 2) group by $k return ($k, count($i))", "5 2")]
    [Arguments("for $i in (1, 2, 1) group by $i := $i + 10 return $i", "11 12")]
    [Arguments("for $i in (1, 2, 1) let $o := $i group by $i := $i + 10 return ($i, $o)", "11 1 1 12 2")]
    public async Task GroupBy_VariableWithoutAnExpression_GroupsByItsOwnValue_AndASameNameShadows(
        string query,
        string expected
    ) => await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "for $a in (1, 2, 1, 2) for $b in ('x', 'y') group by $k1 := $a, $k2 := $b return ($k1, $k2, count($a))",
        "1 x 2 1 y 2 2 x 2 2 y 2"
    )]
    [Arguments(
        "for $a in (1, 1, 2) let $b := ('p', 'q', 'p') group by $k1 := $a, $k2 := $a + 1 return ($k1, $k2)",
        "1 2 2 3"
    )]
    [Arguments("for $i in (1, 2, 3, 4) group by $a := $i mod 2, $b := $i mod 2 return ($a, $b)", "1 1 0 0")]
    [Arguments("for $i in (1, 2, 3, 4) group by $a := $i mod 2 group by $b := $a return ($b, count($i))", "1 2 0 2")]
    public async Task GroupBy_SeveralSpecs_GroupByTheCombinationOfTheKeys(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i in (1, 1.0, 1e0, 2) group by $k := $i return count($i)", "3 1")]
    [Arguments("for $i in (1, xs:double('NaN'), 2, xs:double('NaN')) group by $k := $i return count($i)", "1 2 1")]
    [Arguments("for $i in (xs:float('NaN'), xs:double('NaN')) group by $k := $i return count($i)", "2")]
    [Arguments("for $i in (1, 2, 3, 4) group by $k := ()[. = $i] return count($i)", "4")]
    [Arguments("for $i in (1, 2, 3, 4) group by $k := (if ($i mod 2 = 0) then $i else ()) return count($i)", "2 1 1")]
    [Arguments("for $i in ('1', 1, '1', 1) group by $k := $i return count($i)", "2 2")]
    [Arguments(
        "for $i in (xs:untypedAtomic('a'), 'a', xs:untypedAtomic('b')) group by $k := $i return count($i)",
        "2 1"
    )]
    [Arguments(
        "for $i in (xs:untypedAtomic('a'), 'a') group by $k := $i return $k instance of xs:untypedAtomic",
        "true"
    )]
    [Arguments("for $i in ('a', xs:untypedAtomic('a')) group by $k := $i return $k instance of xs:string", "true")]
    [Arguments("for $i in ('a', 'A', 'a') group by $k := $i return count($i)", "2 1")]
    [Arguments("for $i in (xs:integer(1), xs:decimal(1), xs:float(1)) group by $k := $i return count($i)", "3")]
    [Arguments("for $i in (true(), 1, false(), false()) group by $k := $i return count($i)", "1 1 2")]
    public async Task GroupBy_KeyEquality_FollowsTheRulesOfDeepEqual(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $e in (<a k='1'/>, <a k='2'/>, <a k='1'/>) group by $k := $e/@k return count($e)", "2 1")]
    [Arguments("for $e in (<a>x</a>, <a>y</a>, <a>x</a>) group by $k := $e return string($k)", "x y")]
    [Arguments("for $e in (<a>x</a>, <b>x</b>) group by $k := $e return count($e)", "2")]
    [Arguments("for $e in (<a>1</a>, <a>1.0</a>) group by $k := $e return count($e)", "1 1")]
    [Arguments("for $e in (<a>1</a>, <a>1.0</a>) group by $k := xs:decimal($e) return count($e)", "2")]
    public async Task GroupBy_NodeKeys_AreAtomized(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "for $i in ('a', 'A', 'b') group by $k := $i collation '" + CaseInsensitive + "' return count($i)",
        "2 1"
    )]
    [Arguments("for $i in ('a', 'A', 'b') group by $k := $i return count($i)", "1 1 1")]
    [Arguments("for $i in ('a', 'A', 'b') group by $k := $i collation '" + CaseInsensitive + "' return $k", "a b")]
    [Arguments(
        "for $i in ('a', 'A', 'b') group by $k := $i collation 'http://www.w3.org/2005/xpath-functions/collation/codepoint' return count($i)",
        "1 1 1"
    )]
    [Arguments(
        "for $i in ('a', 'A') for $j in ('x', 'X') group by $p := $i collation '"
            + CaseInsensitive
            + "', $q := $j return count($i)",
        "2 2"
    )]
    [Arguments("for $i in ('a', 'A') group by $i collation '" + CaseInsensitive + "' return $i", "a")]
    public async Task GroupBy_Collation_ComparesTheStringKeys(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i in (1, 2) group by $k as xs:integer := $i return $k", "1 2")]
    [Arguments("for $i in (1, 2) group by $k as xs:anyAtomicType := $i return $k", "1 2")]
    [Arguments("for $i in (1, 2) group by $k as xs:integer? := $i return $k", "1 2")]
    [Arguments("for $i in (1, 2) group by $k as xs:integer? := ()[. = $i] return count($i)", "2")]
    [Arguments("for $i in (1, 2) group by $k as xs:decimal := $i return $k", "1 2")]
    public async Task GroupBy_TypeDeclaration_IsMatchedAgainstTheAtomizedKey(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i in (1, 2) group by $k as xs:string := $i return $k", "XPTY0004")]
    [Arguments("for $i in (1, 2) group by $k as xs:integer := ()[. = $i] return $k", "XPTY0004")]
    [Arguments("for $i in (1, 2) group by $k as empty-sequence() := $i return $k", "XPTY0004")]
    [Arguments("for $i in (1, 2) group by $k := ($i, $i) return $k", "XPTY0004")]
    [Arguments("for $i in (1, 2) group by $k := (1, 2) return $k", "XPTY0004")]
    [Arguments("for $e in (<a>x</a>, <a>y</a>) group by $k := ($e, $e) return $k", "XPTY0004")]
    [Arguments("for $i in ((1, 2), 3) let $s := ($i, $i + 1) group by $s return 1", "XPTY0004")]
    public async Task GroupBy_KeyOfTheWrongTypeOrCardinality_RaisesXPTY0004(string query, string code) =>
        await Assert.That(Run30(query).Code).IsEqualTo(code);

    [Test]
    [Arguments(
        "for $e in (<a g='f'/>, <a g='m'/>, <a g='f'/>) group by $k as xs:untypedAtomic := $e/@g return string($k)",
        "f m"
    )]
    [Arguments("for $e in (<a g='f'/>, <a g='m'/>) group by $k as xs:string := $e/@g return $k", "XPTY0004")]
    [Arguments("for $e in (<a g='f'/>, <a g='m'/>) group by $k as xs:anyAtomicType := $e/@g return string($k)", "f m")]
    public async Task GroupBy_TypeDeclaration_SeesTheUntypedKey_WithoutAConversionToString(
        string query,
        string expected
    )
    {
        var (value, code) = Run30(query);

        await Assert.That(code.Length == 0 ? value : code).IsEqualTo(expected);
    }

    [Test]
    [Arguments("for $i in 1 to 4 group by $k := $i mod 2, $k return ($k, count($i))", "1 2 0 2")]
    [Arguments(
        "for $x in 1 to 4, $y in 1 to 2 let $o := $y group by $y, $y := $x mod 2 return ($y, count($x))",
        "1 4 0 4"
    )]
    [Arguments("for $x in 1 to 4, $y in 1 to 2 group by $y := $y, $y := $x mod 2 return ($y, count($x))", "1 4 0 4")]
    [Arguments("count(for $y in 1 to 10 group by $y := $y, $y := $y mod 2 return $y)", "2")]
    [Arguments("count(for $y in 1 to 10 group by $y := $y mod 2, $y return $y)", "2")]
    public async Task GroupBy_GroupingVariableNamedTwice_TakesTheLastBindingForEverySpecOfThatName(
        string query,
        string expected
    ) => await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i in 1 to 4 group by $a := $i mod 2, $b := $a + 10 return ($a, $b)", "1 11 0 10")]
    [Arguments("for $y in 1 to 8 group by $y := $y mod 4, $y := $y + 10 return $y", "11 12 13 10")]
    [Arguments("for $i in 1 to 4 group by $a := $i mod 2, $b as xs:integer := $a return ($a, $b)", "1 1 0 0")]
    [Arguments("for $i in 1 to 4 group by $a := $i mod 2, $b as xs:string := $a return ($a, $b)", "XPTY0004")]
    public async Task GroupBy_KeyExpression_SeesTheGroupingVariablesOfTheEarlierSpecs(string query, string expected)
    {
        var (value, code) = Run30(query);

        await Assert.That(code.Length == 0 ? value : code).IsEqualTo(expected);
    }

    [Test]
    [Arguments("let $x := 1 return for $i in ('a', 'b') group by $x return ($x, count($i))")]
    [Arguments("let $x := 1 return for $i in ('a', 'b') group by $k := $i, $x return $k")]
    [Arguments("declare variable $x := 1; for $i in ('a', 'b') group by $x return $i")]
    public async Task GroupBy_GroupingVariableWithoutAnExpression_MustBeBoundInTheTupleStream(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XQST0094");

    [Test]
    [Arguments("for $i in (1) group by $missing return $i")]
    [Arguments("for $i in (1) group by $k := $i, $missing return $i")]
    [Arguments("for $i in (1) group by $k := $i, $i, $nothing return $i")]
    public async Task GroupBy_GroupingVariableWithoutAnExpression_MustBeInScope(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XQST0094");

    [Test]
    [Arguments("for $i in (1) group by $k := $k return $i", "XPST0008")]
    [Arguments("for $i in (1) group by $k := $i return $nothing", "XPST0008")]
    [Arguments("for $i in (1) group by $k := $i where $nothing return $i", "XPST0008")]
    public async Task GroupBy_KeyExpression_SeesTheVariablesBeforeTheClauseOnly(string query, string code) =>
        await Assert.That(Run30(query).Code).IsEqualTo(code);

    [Test]
    public async Task GroupBy_UnknownCollation_RaisesXQST0076() =>
        await Assert
            .That(Run30("for $i in (1) group by $k := $i collation 'urn:no-such-collation' return $k").Code)
            .IsEqualTo("XQST0076");

    [Test]
    [Arguments("for $i in (1) group by $k := $i return $k")]
    [Arguments("for $i in (1) group by $i return $i")]
    public async Task GroupBy_UnderVersion10_RaisesXPST0003(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("for $i in (1) group by return $i")]
    [Arguments("for $i in (1) group $i return $i")]
    [Arguments("for $i in (1) group by $k := return $i")]
    [Arguments("for $i in (1) group by $k := $i, return $i")]
    [Arguments("for $i in (1) group by k := $i return $i")]
    [Arguments("for $i in (1) group by $k := $i collation return $i")]
    [Arguments("for $i in (1) group by $k := $i collation 5 return $i")]
    [Arguments("for $i in (1) group by $k as := $i return $i")]
    [Arguments("for $i in (1) group by $ := $i return $i")]
    [Arguments("for $i in (1) group by $k as xs:integer return $i")]
    public async Task GroupBy_BrokenSyntax_RaisesXPST0003(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("let $group := 1 return $group", "1")]
    [Arguments("for $by in (1, 2) return $by", "1 2")]
    [Arguments("let $x := <group/> return name($x)", "group")]
    public async Task GroupBy_AsAName_IsStillANameElsewhere(string query, string expected)
    {
        var (value, code) = Run30(query);

        await Assert.That(code.Length == 0 ? value : code).IsEqualTo(expected);
    }

    [Test]
    [Arguments("for $i in (3, 1, 2, 1) group by $k := $i order by $k return $k", "1 2 3")]
    [Arguments("for $i in (3, 1, 2, 1) group by $k := $i order by $k descending return count($i)", "1 1 2")]
    [Arguments("for $i in (3, 1, 2, 1) order by $i group by $k := $i return $k", "1 2 3")]
    [Arguments("for $i in (1, 2, 3, 4) group by $k := $i mod 2 where $k eq 1 return count($i)", "2")]
    [Arguments("for $i in (1, 2, 3, 4) where $i gt 1 group by $k := $i mod 2 return count($i)", "2 1")]
    [Arguments("for $i in (1, 2, 3, 4) group by $k := $i mod 2 count $c return ($k, $c)", "1 1 0 2")]
    [Arguments("for $i in (1, 2, 3, 4) group by $k := $i mod 2 for $j in $i return ($k, $j)", "1 1 1 3 0 2 0 4")]
    [Arguments("for $i in (1, 2, 3, 4) group by $k := $i mod 2 let $n := count($i) return ($k, $n)", "1 2 0 2")]
    [Arguments("for $i in 1 to 4 group by $k := $i mod 2 order by $k return sum($i)", "6 4")]
    [Arguments("for $i in 1 to 6 group by $a := $i mod 2 order by $a group by $b := $a return count($i)", "3 3")]
    public async Task GroupBy_Combines_WithTheOtherClauses(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $x in (1, 2) return (for $y in (1, 1, 2) group by $k := $y return ($x, $k))", "1 1 1 2 2 1 2 2")]
    [Arguments("let $i := 9 return (for $i in (1, 2, 1) group by $k := $i return $k, $i)", "1 2 9")]
    [Arguments("let $k := 9 return (for $i in (1, 2) group by $k := $i return $k, $k)", "1 2 9")]
    [Arguments("let $o := 8 for $i in (1, 2) group by $k := $i return ($o, $k)", "8 1 8 2")]
    [Arguments("for $i in (1, 2) group by $k := $i return (for $j in $i group by $m := $j return ($k, $m))", "1 1 2 2")]
    public async Task GroupBy_IsScopedToItsFlworExpression_AndRestoresTheShadowedVariables(
        string query,
        string expected
    ) => await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task GroupBy_EachEvaluationStartsEmpty()
    {
        var compiled = XQueryCompiler.TryCompile(
            "for $i in (1, 2, 1) group by $k := $i return count($i)",
            version: XQueryVersion.V30
        );
        using var context = new XPathEvaluationContext();

        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("2 1");
        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("2 1");
    }

    [Test]
    public async Task GroupBy_FailedEvaluation_DoesNotLeakStateIntoTheNextOne()
    {
        var compiled = XQueryCompiler.TryCompile(
            "for $i in (1, 2, 3) group by $k := (if ($i eq 3) then ($i, $i) else $i) return $k",
            version: XQueryVersion.V30
        );
        using var context = new XPathEvaluationContext();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var code = string.Empty;
            try
            {
                _ = compiled.Program!.Evaluate(context);
            }
            catch (XPathException failure)
            {
                code = failure.Diagnostic.Code;
            }

            await Assert.That(code).IsEqualTo("XPTY0004");
        }
    }

    [Test]
    public async Task GroupBy_ConcatenationBeyondTheSequenceSizeLimit_EndsWithTheLimitError()
    {
        var limits = XPathLimits.Default.WithMaxSequenceSize(3);
        var exceeded = XPathLimitErrors.SequenceSizeExceeded.ToString();

        await Assert.That(Code("for $i in 1 to 3 group by $k := 1 return count($i)", limits)).IsEqualTo(string.Empty);
        await Assert.That(Code("for $i in 1 to 4 group by $k := 1 return count($i)", limits)).IsEqualTo(exceeded);
        await Assert
            .That(Code("for $i in 1 to 6 group by $k := $i mod 2 return count($i)", limits))
            .IsEqualTo(string.Empty);
    }

    [Test]
    public async Task GroupBy_ChargesTheWorkBudgetForEachBufferedTuple()
    {
        var one = Used("for $i in (1) group by $k := $i return $k");
        var three = Used("for $i in (1, 1, 1) group by $k := $i return $k");

        await Assert.That(three).IsGreaterThan(one);
    }

    [Test]
    public async Task GroupBy_WorkBeyondTheBudget_EndsWithTheWorkBudgetError()
    {
        const string query = "for $i in (3, 2, 1, 3) group by $k := $i return $k";
        var enough = Used(query);
        var expected = XPathLimitErrors.WorkBudgetExceeded.ToString();

        await Assert.That(Evaluate(query, enough)).IsEqualTo(string.Empty);
        await Assert.That(Evaluate(query, enough - 1)).IsEqualTo(expected);
    }

    [Test]
    public async Task GroupBy_ManyDistinctKeys_AreBoundedByTheWorkBudget()
    {
        const string query = "for $i in 1 to 20000 group by $k := $i return $k";

        await Assert.That(Evaluate(query, 100_000)).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded.ToString());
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
