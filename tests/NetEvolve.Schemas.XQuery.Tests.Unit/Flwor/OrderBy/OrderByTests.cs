namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.OrderBy;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>The <c>order by</c> clause of the FLWOR expression (XQuery 1.0, section 3.8.3): the specs, the empty order, the collation, stability, the key rules, and the work budget.</summary>
public class OrderByTests
{
    private const string CaseInsensitive =
        "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";

    [Test]
    [Arguments("for $i in (3, 1, 2) order by $i return $i", "1 2 3")]
    [Arguments("for $i in (3, 1, 2) order by $i ascending return $i", "1 2 3")]
    [Arguments("for $i in (3, 1, 2) order by $i descending return $i", "3 2 1")]
    [Arguments("for $s in (\"b\", \"c\", \"a\") order by $s return $s", "a b c")]
    [Arguments("for $i in (1, 2, 3) order by -$i return $i", "3 2 1")]
    [Arguments("for $i in () order by $i return $i", "")]
    [Arguments("for $i in (7) order by $i return $i", "7")]
    [Arguments("for $i in (2, 1.5, 3) order by $i return string($i)", "1.5 2 3")]
    [Arguments("for $i in (3, 1, 2) where $i gt 1 order by $i return $i", "2 3")]
    [Arguments("let $x := 5 for $i in (3, 1, 2) order by $i return $i + $x", "6 7 8")]
    public async Task OrderBy_SingleKey_SortsTheTupleStream(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "for $a in (1, 2) for $b in (1, 2) order by $a descending, $b ascending return $a * 10 + $b",
        "21 22 11 12"
    )]
    [Arguments("for $a in (1, 2) for $b in (1, 2) order by $b, $a descending return $a * 10 + $b", "21 11 22 12")]
    [Arguments(
        "for $x in (\"b1\", \"a2\", \"b0\", \"a1\") order by substring($x, 1, 1), substring($x, 2, 1) return $x",
        "a1 a2 b0 b1"
    )]
    [Arguments(
        "for $x in (\"b1\", \"a2\", \"b0\", \"a1\") order by substring($x, 1, 1) descending, substring($x, 2, 1) descending return $x",
        "b1 b0 a2 a1"
    )]
    public async Task OrderBy_SeveralSpecs_CompareInTheOrderOfTheSpecs(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i at $p in (3, 1, 2) order by $i return $p", "2 3 1")]
    [Arguments("for $i at $p in (3, 1, 2) let $d := $i * 2 order by $i return ($p, $d)", "2 2 3 4 1 6")]
    [Arguments("for $i in (2, 1) for $j in (20, 10) order by $j, $i return ($i, $j)", "1 10 2 10 1 20 2 20")]
    [Arguments("for $x in (2, 1) return (for $y in (4, 3) order by $y return $y + $x)", "5 6 4 5")]
    [Arguments(
        "for $x in (3, 1, 2) order by $x return (for $y in (2, 1) order by $y return $x * 10 + $y)",
        "11 12 21 22 31 32"
    )]
    [Arguments("for $i in 1 to 3 let $k := 4 - $i order by $k return ($i, $k)", "3 1 2 2 1 3")]
    [Arguments("let $x := 9 return (for $x in (2, 1) order by $x return $x, $x)", "1 2 9")]
    public async Task OrderBy_TuplesKeepTheirVariables_AndShadowedVariablesAreRestored(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "for $x in (\"b1\", \"a1\", \"b2\", \"a2\") stable order by substring($x, 1, 1) return $x",
        "a1 a2 b1 b2"
    )]
    [Arguments(
        "for $x in (\"b1\", \"a1\", \"b2\", \"a2\") stable order by substring($x, 1, 1) descending return $x",
        "b1 b2 a1 a2"
    )]
    [Arguments("for $x in (\"b1\", \"a1\", \"b2\", \"a2\") order by substring($x, 1, 1) return $x", "a1 a2 b1 b2")]
    [Arguments(
        "for $i in 1 to 50 stable order by $i mod 3 return $i",
        "3 6 9 12 15 18 21 24 27 30 33 36 39 42 45 48 1 4 7 10 13 16 19 22 25 28 31 34 37 40 43 46 49 2 5 8 11 14 17 20 23 26 29 32 35 38 41 44 47 50"
    )]
    public async Task OrderBy_Stable_KeepsTheInputOrderOfEqualKeys(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "for $i at $p in (3, 1, 2) let $k := (if ($i eq 1) then () else $i) order by $k empty least return $p",
        "2 3 1"
    )]
    [Arguments(
        "for $i at $p in (3, 1, 2) let $k := (if ($i eq 1) then () else $i) order by $k empty greatest return $p",
        "3 1 2"
    )]
    [Arguments(
        "for $i at $p in (3, 1, 2) let $k := (if ($i eq 1) then () else $i) order by $k descending empty least return $p",
        "1 3 2"
    )]
    [Arguments(
        "for $i at $p in (3, 1, 2) let $k := (if ($i eq 1) then () else $i) order by $k descending empty greatest return $p",
        "2 1 3"
    )]
    [Arguments("for $i at $p in (3, 1, 2) let $k := (if ($i eq 1) then () else $i) order by $k return $p", "2 3 1")]
    [Arguments("for $i at $p in (1, 2, 3) let $k := () order by $k empty greatest return $p", "1 2 3")]
    public async Task OrderBy_EmptyKey_IsLeastOrGreatest(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare default order empty greatest; ", "2 3 1")]
    [Arguments("declare default order empty least; ", "1 2 3")]
    [Arguments("", "1 2 3")]
    public async Task OrderBy_DeclaredDefaultOrder_AppliesToASpecWithoutOne(string prolog, string expected) =>
        await Assert
            .That(
                Run(prolog + "for $i at $p in (3, 1, 2) let $k := (if ($p eq 1) then () else $p) order by $k return $p")
            )
            .IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "declare default order empty greatest; for $p in (1, 2, 3) order by (if ($p eq 1) then () else $p) empty least return $p",
        "1 2 3"
    )]
    [Arguments(
        "declare default order empty greatest; for $p in (1, 2, 3) order by (if ($p eq 1) then () else $p) descending return $p",
        "1 3 2"
    )]
    [Arguments(
        "declare default order empty greatest; declare function local:f() { for $p in (1, 2) order by (if ($p eq 1) then () else $p) return $p }; local:f()",
        "2 1"
    )]
    [Arguments(
        "declare default order empty greatest; declare variable $v := for $p in (1, 2) order by (if ($p eq 1) then () else $p) return $p; $v",
        "2 1"
    )]
    [Arguments(
        "declare default order empty greatest; string(<a>{ for $p in (1, 2) order by (if ($p eq 1) then () else $p) return $p }</a>)",
        "2 1"
    )]
    public async Task OrderBy_DeclaredDefaultOrder_ReachesEveryBody_AndASpecOverridesIt(
        string query,
        string expected
    ) => await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $x at $p in (2, xs:double(\"NaN\"), 1) order by $x empty least return $p", "2 3 1")]
    [Arguments("for $x at $p in (2, xs:double(\"NaN\"), 1) order by $x empty greatest return $p", "3 1 2")]
    [Arguments("for $x at $p in (2, xs:double(\"NaN\"), 1) order by $x descending empty least return $p", "1 3 2")]
    [Arguments("for $x at $p in (xs:double(\"NaN\"), 1, xs:double(\"NaN\")) stable order by $x return $p", "1 3 2")]
    public async Task OrderBy_NaN_SitsWithTheEmptyKeys(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "for $i at $p in (1, 2, 3) let $k := (if ($i eq 1) then () else if ($i eq 2) then xs:double(\"NaN\") else 5) order by $k empty least return $p",
        "1 2 3"
    )]
    [Arguments(
        "for $i at $p in (1, 2, 3) let $k := (if ($i eq 1) then () else if ($i eq 2) then xs:double(\"NaN\") else 5) order by $k empty greatest return $p",
        "3 2 1"
    )]
    public async Task OrderBy_EmptyAgainstNaN_PutsTheEmptyKeyAtTheOuterEnd(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $s in (\"Banana\", \"apple\", \"Cherry\") order by $s return $s", "Banana Cherry apple")]
    [Arguments(
        "for $s in (\"Banana\", \"apple\", \"Cherry\") order by $s collation \"" + CaseInsensitive + "\" return $s",
        "apple Banana Cherry"
    )]
    [Arguments(
        "for $s in (\"Banana\", \"apple\", \"Cherry\") order by $s descending collation \""
            + CaseInsensitive
            + "\" return $s",
        "Cherry Banana apple"
    )]
    [Arguments(
        "for $s in (\"Banana\", \"apple\", \"Cherry\") order by $s empty least collation \""
            + CaseInsensitive
            + "\" return $s",
        "apple Banana Cherry"
    )]
    [Arguments(
        "for $s in (\"Banana\", \"apple\", \"Cherry\") order by $s collation 'http://www.w3.org/2005/xpath-functions/collation/codepoint' return $s",
        "Banana Cherry apple"
    )]
    public async Task OrderBy_Collation_OrdersTheStringKeys(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task OrderBy_DefaultCollationOfTheStaticContext_AppliesWithoutAClause()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithDefaultCollation(CaseInsensitive).Build();
        var compiled = XQueryCompiler.Compile(
            "for $s in (\"Banana\", \"apple\", \"Cherry\") order by $s return $s",
            context
        );

        using var evaluation = new XPathEvaluationContext();

        await Assert.That(Render(compiled.Evaluate(evaluation))).IsEqualTo("apple Banana Cherry");
    }

    [Test]
    public async Task OrderBy_UnknownCollation_IsXQST0076() =>
        await Assert
            .That(Run("for $s in (\"a\", \"b\") order by $s collation \"http://example.invalid/none\" return $s"))
            .IsEqualTo((string.Empty, "XQST0076"));

    [Test]
    [Arguments("for $i in (xs:untypedAtomic(\"9\"), xs:untypedAtomic(\"10\")) order by $i return string($i)", "10 9")]
    [Arguments("for $i in (xs:untypedAtomic(\"b\"), \"a\") order by $i return string($i)", "a b")]
    [Arguments("for $i in (\"10\", xs:untypedAtomic(\"9\")) order by $i return string($i)", "10 9")]
    public async Task OrderBy_UntypedAtomicKey_IsComparedAsAString(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i in (1, 2) order by ($i, $i) return $i")]
    [Arguments("for $i in (1, 2) order by (1, 2) return $i")]
    [Arguments("for $i in (1) order by (1, 2) return $i")]
    [Arguments("for $i in (1, 2) order by 1 to 2 return $i")]
    public async Task OrderBy_KeyWithTwoItems_IsXPTY0004(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments("for $i in (1, \"a\") order by $i return $i")]
    [Arguments("for $i in (\"a\", 1, 2) order by $i return $i")]
    [Arguments("for $i in (1, 2, \"a\", 3) order by $i return $i")]
    [Arguments("for $i in (xs:date(\"2000-01-01\"), 1) order by $i return $i")]
    [Arguments("for $i in (true(), 1) order by $i return $i")]
    public async Task OrderBy_IncomparableKeyTypes_IsXPTY0004(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments("for $i in (1, 2) order by $i, (1, 2) return $i")]
    public async Task OrderBy_KeyWithTwoItemsInALaterSpec_IsXPTY0004(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    public async Task OrderBy_SingleTuple_ComparesNothing() =>
        await Assert.That(Run("for $i in (1) order by $i return $i")).IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments("for $i in (1, 2) order by return $i")]
    [Arguments("for $i in (1, 2) order $i return $i")]
    [Arguments("for $i in (1, 2) order by $i, return $i")]
    [Arguments("for $i in (1, 2) order by $i empty return $i")]
    [Arguments("for $i in (1, 2) order by $i empty middle return $i")]
    [Arguments("for $i in (1, 2) order by $i collation return $i")]
    [Arguments("for $i in (1, 2) order by $i collation $i return $i")]
    [Arguments("for $i in (1, 2) order by $i ascending descending return $i")]
    [Arguments("for $i in (1, 2) order by $i collation \"" + CaseInsensitive + "\" descending return $i")]
    [Arguments("for $i in (1, 2) order by $i order by $i return $i")]
    [Arguments("for $i in (1, 2) order by $i where $i return $i")]
    [Arguments("for $i in (1, 2) order by $i let $j := 1 return $i")]
    [Arguments("for $i in (1, 2) stable return $i")]
    [Arguments("for $i in (1, 2) stable by $i return $i")]
    [Arguments("for $i in (1, 2) stable order $i return $i")]
    public async Task OrderBy_MalformedClause_IsASyntaxError(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    [Arguments(
        "for $i in (1, 2) order by $i descending empty greatest collation \"" + CaseInsensitive + "\" return $i",
        "2 1"
    )]
    [Arguments("for $i in (1, 2) order by $i empty least descending return $i", "XPST0003")]
    [Arguments("for $order in (2, 1) order by $order return $order", "1 2")]
    [Arguments("for $stable in (2, 1) stable order by $stable return $stable", "1 2")]
    [Arguments("for $i in (2, 1) order by (: key :) $i (: mode :) descending return $i", "2 1")]
    [Arguments("for $i in (2, 1) order by empty($i) return $i", "2 1")]
    [Arguments(
        "for $i in (1, 2) order by $i return (for $j in (4, 3) order by $j descending return $i + $j)",
        "5 4 6 5"
    )]
    public async Task OrderBy_ModifierGrammar_FollowsTheSpecification(string query, string expected)
    {
        var (value, code) = Run(query);

        await Assert.That(code.Length == 0 ? value : code).IsEqualTo(expected);
    }

    [Test]
    public async Task OrderBy_ManyTuples_AreSortedStably()
    {
        var (value, code) = Run("for $i in 1 to 2000 order by $i mod 7, -$i return $i");
        var expected = Enumerable
            .Range(1, 2000)
            .OrderBy(i => i % 7)
            .ThenByDescending(i => i)
            .Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture));

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(value).IsEqualTo(string.Join(" ", expected));
    }

    [Test]
    public async Task OrderBy_ChargesTheWorkBudgetForEachComparison()
    {
        // Merge sort of three keys: the sorted input needs two comparisons, the reversed input needs three; everything else the two queries do is equal.
        var sorted = Used("for $i in (1, 2, 3) order by $i return $i");
        var reversed = Used("for $i in (3, 2, 1) order by $i return $i");

        await Assert.That(reversed - sorted).IsEqualTo(1);
    }

    [Test]
    public async Task OrderBy_ComparisonsBeyondTheBudget_EndWithTheWorkBudgetError()
    {
        const string query = "for $i in (3, 2, 1) order by $i return $i";
        var enough = Used(query);
        var expected = XPathLimitErrors.WorkBudgetExceeded.ToString();

        await Assert.That(Evaluate(query, enough)).IsEqualTo(string.Empty);
        await Assert.That(Evaluate(query, enough - 1)).IsEqualTo(expected);
    }

    [Test]
    public async Task OrderBy_LargeSort_IsBoundedByTheWorkBudget()
    {
        const string query = "for $i in 1 to 20000 order by -$i return $i";

        await Assert.That(Evaluate(query, 30_000)).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded.ToString());
    }

    private static long Used(string query)
    {
        var budget = new XPathWorkBudget(long.MaxValue);
        using var context = new XPathEvaluationContext { WorkBudget = budget };
        _ = XQueryCompiler.Compile(query).Evaluate(context);
        return budget.Used;
    }

    private static string Evaluate(string query, long limit)
    {
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(limit) };
        try
        {
            _ = XQueryCompiler.Compile(query).Evaluate(context);
            return string.Empty;
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code;
        }
    }
}
