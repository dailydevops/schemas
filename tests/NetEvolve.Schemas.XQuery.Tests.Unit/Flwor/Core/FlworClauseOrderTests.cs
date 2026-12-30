namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.Core;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>The clause order of the FLWOR expression (XQuery 3.0, section 3.12) and <c>allowing empty</c> on the <see langword="for"/> clause, next to the unchanged order rule of XQuery 1.0.</summary>
public class FlworClauseOrderTests
{
    [Test]
    [Arguments("for $i in (1, 2, 3, 4) where $i gt 1 where $i lt 4 return $i", "2 3")]
    [Arguments("for $i in (1, 2, 3, 4) where $i gt 1 let $j := $i * 10 return $j", "20 30 40")]
    [Arguments("for $i in (1, 2) where $i gt 0 for $j in (10, 20) return $i + $j", "11 21 12 22")]
    [Arguments("for $i in (1, 2, 3) let $j := $i * 2 where $j gt 2 let $k := $j + 1 where $k lt 7 return $k", "5")]
    [Arguments("for $i in (3, 1, 2) order by $i let $j := $i * 2 return $j", "2 4 6")]
    [Arguments("for $i in (3, 1, 2) order by $i for $j in (1, 2) return $i * 10 + $j", "11 12 21 22 31 32")]
    [Arguments("for $i in (3, 1, 2) order by $i where $i gt 1 return $i", "2 3")]
    [Arguments("for $i in (1, 2, 3) where $i ne 2 order by $i descending where $i gt 0 return $i", "3 1")]
    [Arguments("for $i in (1, 2, 3) order by $i descending order by $i return $i", "1 2 3")]
    [Arguments(
        "for $a in (1, 2) for $b in (1, 2) order by $a descending for $c in (1, 2) order by $b return ($a, $b, $c)",
        "2 1 1 2 1 2 1 1 1 1 1 2 2 2 1 2 2 2 1 2 1 1 2 2"
    )]
    [Arguments("let $x := 1 let $y := 2 let $x := $x + $y return $x", "3")]
    [Arguments("let $x := 3 where $x gt 2 for $i in (1, 2) return $x * $i", "3 6")]
    [Arguments("let $x := 3 order by $x let $y := $x + 1 where $y gt 3 return $y", "4")]
    public async Task Flwor_Version30_AcceptsRepeatedAndInterleavedClauses(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $a in 1 where true() where true() return $a")]
    [Arguments("for $a in 1 where true() for $b in 2 return $a")]
    [Arguments("for $a in 1 where true() let $b := 2 return $a")]
    [Arguments("for $a in 1 order by $a for $b in 2 return $a")]
    [Arguments("for $a in 1 order by $a let $b := 2 return $a")]
    [Arguments("for $a in 1 order by $a where true() return $a")]
    [Arguments("for $a in 1 order by $a order by $a return $a")]
    public async Task Flwor_Version10_KeepsTheFixedClauseOrder(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    [Arguments("for $i in (1, 2, 3, 4) where $i gt 1 where $i lt 4 return $i", "2 3")]
    [Arguments("for $i in (3, 1, 2) order by $i for $j in (1, 2) return $i * 10 + $j", "11 12 21 22 31 32")]
    public async Task Flwor_Version10_AcceptsTheSameQueryOnlyUnderVersion30(string query, string expected)
    {
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));
    }

    [Test]
    [Arguments("where true() return 1")]
    [Arguments("order by 1 return 1")]
    [Arguments("count $c return 1")]
    [Arguments("for $a in 1 where return $a")]
    [Arguments("for $a in 1 order by return $a")]
    [Arguments("for $a in 1 for return $a")]
    public async Task Flwor_Version30_RequiresAnInitialForOrLetClause(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("for $i allowing empty in () return 'x'", "x")]
    [Arguments("for $i allowing empty in () return count($i)", "0")]
    [Arguments("for $i allowing empty in (1, 2) return $i", "1 2")]
    [Arguments("for $i allowing empty at $p in () return $p", "0")]
    [Arguments("for $i allowing empty at $p in (5, 6) return $p", "1 2")]
    [Arguments("for $i allowing empty at $p in () return (count($i), $p)", "0 0")]
    [Arguments("for $i allowing empty in (1 to 0) return 'x'", "x")]
    [Arguments("for $i allowing empty in () where empty($i) return 'e'", "e")]
    [Arguments("for $i in (1, 2), $j allowing empty in () return ($i, count($j))", "1 0 2 0")]
    [Arguments("for $i as xs:integer? allowing empty in () return count($i)", "0")]
    [Arguments("for $i as xs:integer? allowing empty at $p in (7) return ($i, $p)", "7 1")]
    [Arguments("for $i allowing empty in (for $x in () return $x) return 'x'", "x")]
    [Arguments(
        "for $i in (1, 2) for $j allowing empty in (if ($i eq 1) then () else 9) return ($i, count($j))",
        "1 0 2 1"
    )]
    [Arguments("for $i allowing empty in () order by $i return 'x'", "x")]
    public async Task For_AllowingEmpty_BindsTheEmptySequenceOnce(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i in () return 'x'", "")]
    [Arguments("for $i allowing empty in (1) return 'x'", "x")]
    public async Task For_WithoutAllowingEmpty_DropsTheTupleOfAnEmptySource(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i allowing empty in () return 'x'")]
    [Arguments("for $i allowing empty at $p in (1) return 'x'")]
    public async Task For_AllowingEmpty_UnderVersion10_RaisesXPST0003(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("for $i allowing empty in return 1")]
    [Arguments("for $i allowing in () return 1")]
    [Arguments("for $i allowing empty () return 1")]
    [Arguments("for $i at $p allowing empty in () return 1")]
    public async Task For_AllowingEmpty_BrokenSyntax_RaisesXPST0003(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("for $i as xs:integer allowing empty in () return 1")]
    public async Task For_AllowingEmpty_WithATypeThatRefusesTheEmptySequence_RaisesXPTY0004(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("for $i allowing empty at $i in () return 1")]
    public async Task For_AllowingEmpty_WithEqualNames_RaisesXQST0089(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XQST0089");

    [Test]
    [Arguments("for $x allowing empty in 1 to 5 return $x", "1 2 3 4 5")]
    [Arguments("for $i allowing empty in () return count($i)", "0")]
    [Arguments("for $i allowing empty at $p in () return (count($i), $p)", "0 0")]
    [Arguments("for $i allowing empty at $p in (5, 6) return $p", "1 2")]
    [Arguments("for $i in (1, 2), $j allowing empty in () return ($i, count($j))", "1 0 2 0")]
    [Arguments("for member $m in [1, 2], $j allowing empty in () return ($m, count($j))", "1 0 2 0")]
    [Arguments("for $j allowing empty in (), member $m in [1, 2] return ($m, count($j))", "1 0 2 0")]
    [Arguments("for $i as xs:integer? allowing empty in () return count($i)", "0")]
    [Arguments("for $i as xs:double allowing empty in (1) return $i instance of xs:double", "true")]
    public async Task For_AllowingEmpty_UnderVersion40_BehavesAsUnderVersion30(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i as xs:integer allowing empty in () return 1", "XPTY0004")]
    [Arguments("for $i as xs:integer+ allowing empty in () return 1", "XPTY0004")]
    [Arguments("for $i allowing empty at $i in () return 1", "XQST0089")]
    [Arguments("for $i allowing in () return 1", "XPST0003")]
    [Arguments("for member $m allowing empty in [] return 1", "XPST0003")]
    [Arguments("for key $k allowing empty in map {} return 1", "XPST0003")]
    [Arguments("for value $v allowing empty in map {} return 1", "XPST0003")]
    public async Task For_AllowingEmpty_UnderVersion40_Errors_RaiseTheirCode(string query, string code) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo(code);

    [Test]
    public async Task Flwor_Version30_ShadowedVariablesAreRestoredAfterAMidStreamSort()
    {
        const string query = "let $i := 'outer' return (for $i in (2, 1) order by $i for $j in (1) return $i * $j, $i)";

        await Assert.That(Run30(query)).IsEqualTo(("1 2 outer", string.Empty));
    }

    [Test]
    public async Task Flwor_RecursionDepthLimit_StillBoundsTheNumberOfClauses_UnderVersion30()
    {
        var clauses = string.Concat(Enumerable.Repeat(" where true()", 30));
        var query = "for $i in (1) " + clauses + " return $i";
        var statics = XPathStaticContext.Default.ToBuilder().WithMaxRecursionDepth(10).Build();

        var result = XQueryCompiler.TryCompile(query, statics, version: XQueryVersion.V30);
        var code = result.Success ? Evaluate(result) : result.Diagnostic.Code;

        await Assert.That(code).IsNotEqualTo(string.Empty);
        await Assert.That(code).IsNotEqualTo("XPST0003");

        var within = XQueryCompiler.TryCompile(
            "for $i in (1) where true() where true() return $i",
            statics,
            version: XQueryVersion.V30
        );
        await Assert.That(within.Success).IsTrue();
    }

    private static string Evaluate(XQueryProgramCompileResult result)
    {
        try
        {
            using var context = new XPathEvaluationContext();
            _ = result.Program!.Evaluate(context);
            return string.Empty;
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code;
        }
    }

    private static (string Value, string Code) Run30(string query) => RunAt(query, XQueryVersion.V30);

    private static (string Value, string Code) RunAt(string query, XQueryVersion level)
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
