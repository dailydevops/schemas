namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.Core;

using System.Text;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class FlworClauseTests
{
    [Test]
    [Arguments("for $i in (1, 2, 3) let $j := $i * 10 return $j", "10 20 30")]
    [Arguments("let $a := (1, 2) for $i in $a let $b := $i + 1 for $j in ($b, $b) return ($i, $j)", "1 2 1 2 2 3 2 3")]
    [Arguments("for $i in 1 to 2 for $j in 1 to 2 return $i * 10 + $j", "11 12 21 22")]
    [Arguments("for $i in 1 to 2, $j in 1 to 2 return $i * 10 + $j", "11 12 21 22")]
    [Arguments("let $a := 1, $b := $a + 1 let $c := $a + $b return ($a, $b, $c)", "1 2 3")]
    [Arguments("let $x := () return count($x)", "0")]
    [Arguments("for $i in () return 1", "")]
    [Arguments("let $x := (1, 2, 3) return $x[. gt 1]", "2 3")]
    public async Task Flwor_NestedForAndLet_EvaluatesInTupleOrder(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $a in (1, 2, 3) for $b in (2, 3, 4) where $a = $b return ($a, $b)", "2 2 3 3")]
    [Arguments("for $a in (1, 2, 3), $b in (2, 3, 4) where $a lt $b return $a * 10 + $b", "12 13 14 23 24 34")]
    [Arguments("let $s := (1, 2, 3, 4) where count($s) gt 3 return sum($s)", "10")]
    [Arguments("let $s := (1, 2) where count($s) gt 3 return sum($s)", "")]
    [Arguments("for $a in 1 to 4 let $sq := $a * $a where $sq gt 4 return $sq", "9 16")]
    [Arguments("for $i in 1 to 3 where some $j in (2, 3) satisfies $i = $j return $i", "2 3")]
    [Arguments("for $i in 1 to 3 where if ($i eq 2) then true() else false() return $i", "2")]
    [Arguments("for $i in (1, 2) where (: a comment :) $i eq 2 return $i", "2")]
    [Arguments("for $i in (\"a\", \"\", \"b\") where $i return $i", "a b")]
    public async Task Flwor_WhereClause_FiltersTheTupleStream(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i at $p in (\"a\", \"b\", \"c\") return ($i, $p)", "a 1 b 2 c 3")]
    [Arguments("for $i at $p in (10, 20, 30) where $p gt 1 return $i", "20 30")]
    [Arguments("for $i at $p in 5 to 7 return $p", "1 2 3")]
    [Arguments(
        "for $i at $p in (\"x\", \"y\"), $j at $q in (\"u\", \"v\") return concat($i, $p, $j, $q)",
        "x1u1 x1v2 y2u1 y2v2"
    )]
    [Arguments("for $i in (1, 2) for $j at $p in (5, 6) return ($i, $p)", "1 1 1 2 2 1 2 2")]
    public async Task Flwor_PositionalVariable_TakesTheOneBasedPosition(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $x in 1 return (for $x in 2 return $x, $x)", "2 1")]
    [Arguments("for $x in (1, 2) let $x := $x * 10 return $x", "10 20")]
    [Arguments("let $x := 1 return (let $x := 2 return $x, $x)", "2 1")]
    public async Task Flwor_ShadowedVariable_IsRestoredAfterTheInnerExpression(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $v as xs:integer in (1, 2) return $v", "1 2")]
    [Arguments("for $v as xs:integer* in (1, 2) return $v", "1 2")]
    [Arguments("for $v as item() in (1, \"a\") return $v", "1 a")]
    [Arguments("for $v as xs:integer at $p in (5, 6) return $p", "1 2")]
    [Arguments("for $v as xs:integer? at $p in (5, 6) return $p", "1 2")]
    [Arguments("let $v as xs:integer := 3 return $v", "3")]
    [Arguments("let $v as xs:integer* := (1, 2) return $v", "1 2")]
    [Arguments("let $v as xs:integer+ := (1, 2) return count($v)", "2")]
    [Arguments("let $v as item()* := () return count($v)", "0")]
    [Arguments("let $v as empty-sequence() := () return count($v)", "0")]
    [Arguments("let $v as xs:decimal := 100 return $v", "100")]
    [Arguments("let $v as xs:string := \"s\", $w as xs:integer := 2 return ($v, $w)", "s 2")]
    [Arguments("for $v (: type follows :) as (: the type :) xs:integer in (1) return $v", "1")]
    [Arguments("some $v as xs:integer in (1, 2) satisfies $v eq 2", "true")]
    [Arguments("every $v as xs:integer* in (1, 2), $w as xs:string in \"a\" satisfies $v gt 0", "true")]
    public async Task Flwor_DeclaredType_IsParsedAndAccepted(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("let $v as xs:integer := \"a\" return $v")]
    [Arguments("let $v as xs:double := 1 return $v")]
    [Arguments("let $v as xs:integer := (1, 2) return $v")]
    [Arguments("let $v as xs:integer+ := () return $v")]
    [Arguments("let $v as empty-sequence() := 1 return $v")]
    [Arguments("for $v as xs:string in (\"a\", 1) return $v")]
    [Arguments("for $v as xs:integer in (1, \"a\") return $v")]
    [Arguments("for $v as xs:integer at $p in (1, 2.5) return $v")]
    [Arguments("some $v as xs:string in (1, 2) satisfies true()")]
    [Arguments("every $v as xs:double in 1 satisfies true()")]
    public async Task Flwor_DeclaredType_FailingTheMatch_RaisesXPTY0004(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("for $a at $a in (1, 2) return $a")]
    [Arguments("for $a at $b in (1, 2), $c at $c in (1, 2) return $a")]
    [Arguments("for $xs:a at $xs:a in (1) return 1")]
    [Arguments("for $i in 1 for $a as xs:integer at $a in (1) return 1")]
    public async Task Flwor_ForVariableAndPositionalVariableOfTheSameName_RaisesXQST0089(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XQST0089");

    [Test]
    [Arguments("for $a at $b in (1, 2) return ($a, $b)")]
    [Arguments("for $xs:a at $fn:a in (1) return 1")]
    [Arguments("for $a in (1), $b at $a in (2) return 1")]
    public async Task Flwor_ForVariableAndPositionalVariableOfDifferentNames_AreAccepted(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo(string.Empty);

    [Test]
    [Arguments("for $a in 1 return $b", "XPST0008")]
    [Arguments("for $a in $a return $a", "XPST0008")]
    [Arguments("for $a in (1, $a) return 1", "XPST0008")]
    [Arguments("for $a in 1, $b in $c return 1", "XPST0008")]
    [Arguments("for $a in $b, $b in 1 return 1", "XPST0008")]
    [Arguments("let $a := $a return $a", "XPST0008")]
    [Arguments("let $a := $b let $b := 1 return $a", "XPST0008")]
    [Arguments("let $a := 1, $b := $c, $c := 2 return $b", "XPST0008")]
    [Arguments("for $a in 1 where $b return $a", "XPST0008")]
    [Arguments("for $a in 1 return 1, $a", "XPST0008")]
    [Arguments("for $a at $p in 1 return $q", "XPST0008")]
    [Arguments("for $a at $p in $p return 1", "XPST0008")]
    [Arguments("for $a at $p in $a return 1", "XPST0008")]
    [Arguments("let $a := 1 return (for $b in 2 return $b, $b)", "XPST0008")]
    [Arguments("for $a in 1 return $zz:b", "XPST0081")]
    public async Task Flwor_VariableOutOfScope_RaisesXPST0008(string query, string code) =>
        await Assert.That(Run(query).Code).IsEqualTo(code);

    [Test]
    [Arguments("for $a in 1")]
    [Arguments("for $a in 1 where true()")]
    [Arguments("let $a := 1")]
    [Arguments("let $a := 1 where true()")]
    [Arguments("for $a in 1 where true() where true() return $a")]
    [Arguments("for $a in 1 where true() for $b in 2 return $a")]
    [Arguments("for $a in 1 where true() let $b := 2 return $a")]
    [Arguments("for $a in 1, return $a")]
    [Arguments("let $a := 1, return $a")]
    [Arguments("for $a in 1 where true(), true() return $a")]
    [Arguments("for $a in 1 where return $a")]
    [Arguments("for $a in 1 return")]
    [Arguments("for $a return 1")]
    [Arguments("for $a in return 1")]
    [Arguments("for a in 1 return 1")]
    [Arguments("for $a at in 1 return 1")]
    [Arguments("for $a at p in 1 return 1")]
    [Arguments("for $a as in 1 return 1")]
    [Arguments("for $a at $p as xs:integer in 1 return 1")]
    [Arguments("let $a = 1 return $a")]
    [Arguments("let $a in 1 return $a")]
    [Arguments("let $a at $p := 1 return $a")]
    [Arguments("let $a := return 1")]
    [Arguments("let $a as := 1 return 1")]
    [Arguments("let $a := 1 return")]
    [Arguments("where true() return 1")]
    [Arguments("return 1")]
    [Arguments("for $a in 1 return 1 return 2")]
    [Arguments("for $a in 1 let $b return 1")]
    public async Task Flwor_BrokenSyntax_RaisesXPST0003(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");

    [Test]
    public async Task Let_AsNameTest_IsStillAPathStep()
    {
        // Without a `$` after it, `let` and `where` are element names, as in XQuery 1.0 where keywords are not reserved.
        await Assert.That(Run("let").Code).IsEqualTo("XPDY0002");
        await Assert.That(Run("let/a").Code).IsEqualTo("XPDY0002");
        await Assert.That(Run("for $i in (1, 2) return (let, $i)[2]")).IsEqualTo(("", "XPDY0002"));
        await Assert.That(Run("count(for $i in 1 to 3 return $i) eq 3")).IsEqualTo(("true", string.Empty));
    }

    [Test]
    public async Task Flwor_KeywordsAfterTheirOperand_AreTakenByTheirText()
    {
        // After an operand the XPath 2.0 lexer reads for, let, where, as, at, and `in` after an occurrence indicator as plain names.
        await Assert.That(Run("for $i in 1 to 2 for $j in 3 to 4 return $i + $j")).IsEqualTo(("4 5 5 6", string.Empty));
        await Assert
            .That(Run("for $i in (1) let $j := 2 let $k := 3 where $i return ($i, $j, $k)"))
            .IsEqualTo(("1 2 3", string.Empty));
        await Assert.That(Run("for $i as item()* in (1) return $i")).IsEqualTo(("1", string.Empty));
        await Assert.That(Run("for $i as xs:integer+ in (1) return $i")).IsEqualTo(("1", string.Empty));
        await Assert.That(Run("let $i as item()* := 1 return $i")).IsEqualTo(("1", string.Empty));
        await Assert.That(Run("let $i as xs:integer+ := 1 return $i")).IsEqualTo(("1", string.Empty));
        await Assert.That(Run("let $i as xs:integer? := 1 return $i")).IsEqualTo(("1", string.Empty));
        await Assert.That(Run("let $i:=1 return $i")).IsEqualTo(("1", string.Empty));
        await Assert.That(Run("let $i :=(1)return $i")).IsEqualTo(("1", string.Empty));
        await Assert.That(Run("let$i:=1 return $i")).IsEqualTo(("1", string.Empty));
        await Assert.That(Run("for $i in(1)return $i")).IsEqualTo(("1", string.Empty));
        await Assert.That(Run("for $i in (1) where -$i lt 0 return $i")).IsEqualTo(("1", string.Empty));
        // `*` after `where` is a wildcard step, not a multiplication: it parses and fails only for the missing context item.
        await Assert.That(Run("for $i in (1, 2) where * return 1").Code).IsEqualTo("XPDY0002");
        await Assert
            .That(Run("let $a := 1 (: c :) let (: d :) $b := 2 return ($a, $b)"))
            .IsEqualTo(("1 2", string.Empty));
    }

    [Test]
    public async Task Flwor_InsideOtherExpressions_Composes()
    {
        await Assert.That(Run("count(for $i in 1 to 5 where $i mod 2 eq 1 return $i)")).IsEqualTo(("3", string.Empty));
        await Assert
            .That(Run("(for $i in (1, 2) return $i) , (let $a := 3 return $a)"))
            .IsEqualTo(("1 2 3", string.Empty));
        await Assert.That(Run("1 + (let $a := 2 return $a)")).IsEqualTo(("3", string.Empty));
        await Assert.That(Run("if (true()) then (let $a := 1 return $a) else 2")).IsEqualTo(("1", string.Empty));
        await Assert
            .That(Run("for $i in (for $j in 1 to 3 return $j * 2) return $i + 1"))
            .IsEqualTo(("3 5 7", string.Empty));
        await Assert
            .That(Run("some $i in (for $j in 1 to 3 return $j) satisfies $i eq 3"))
            .IsEqualTo(("true", string.Empty));
        await Assert
            .That(Run("for $i in 1 to 2 return for $j in 1 to 2 return let $k := $i * $j return $k"))
            .IsEqualTo(("1 2 2 4", string.Empty));
    }

    [Test]
    [Arguments("(5, 6, 7)[let $p := position() return $p eq 2]", "6")]
    [Arguments("(5, 6, 7)[let $n := 2 return $n]", "6")]
    [Arguments("(5, 6, 7)[let $l := last() return . eq $l + 4]", "7")]
    [Arguments("(5, 6, 7)[for $p in position() where $p gt 1 return . eq 7]", "7")]
    [Arguments("(5, 6, 7)[for $x in 1 return position() eq 3]", "7")]
    [Arguments("for $i in (1, 2) return (10, 20, 30)[position() eq $i]", "10 20")]
    public async Task Flwor_InsideAPredicate_SeesTheFocusOfThePredicate(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $i at $p in (1, 2) let $j := $i + $p where $j gt 1 return ($i, $p, $j)", "1 1 2 2 2 4")]
    [Arguments("let $a as xs:integer := 1 for $b as xs:integer in ($a, 2) return $b", "1 2")]
    public async Task Flwor_WithStaticTypingEnabled_Compiles(string query, string expected)
    {
        var context = XPathStaticContext.Default.ToBuilder().WithStaticTyping().Build();

        var compiled = XQueryCompiler.TryCompile(query, context);

        await Assert.That(compiled.Success).IsTrue();
        using var evaluation = new XPathEvaluationContext();
        await Assert.That(Render(compiled.Program!.Evaluate(evaluation))).IsEqualTo(expected);
    }

    [Test]
    public async Task Flwor_BodyOfTheModule_IsTheFlworNode()
    {
        var module = XQueryCompiler.Compile("for $i in 1 let $j := 2 where true() return $i").Module;

        await Assert.That(module.Body.GetType().Name).IsEqualTo("FlworExpression");
    }

    [Test]
    public async Task Flwor_UnboundedLoopOfTheIssue_EndsWithTheLimitErrorOfXPath()
    {
        // The range of the issue example is beyond the range size limit, which XPath and XQuery both report before the first iteration.
        const string query = "for $i in 1 to 100000000 return $i";

        await Assert.That(Evaluate(query, xquery: true)).IsEqualTo(Evaluate(query, xquery: false));
        await Assert.That(Evaluate(query, xquery: true)).IsEqualTo(XPathLimitErrors.RangeSizeExceeded.ToString());
    }

    [Test]
    public async Task Flwor_UnboundedLoopOfTheIssue_WithTheRangeLimitRaised_EndsWithTheWorkBudgetError()
    {
        // With the default limits the range of the issue example is refused before the first iteration; with the range size limit raised,
        // the work budget is what stops the loop, and it raises the error code of the XPath package for the same expression.
        const string query = "for $i in 1 to 100000000 return $i";
        var limits = XPathLimits.Default.WithMaxRangeSize(long.MaxValue);
        var expected = XPathLimitErrors.WorkBudgetExceeded.ToString();

        foreach (var xquery in new[] { false, true })
        {
            using var context = new XPathEvaluationContext
            {
                Limits = limits,
                WorkBudget = new XPathWorkBudget(10_000),
            };
            var code = string.Empty;
            try
            {
                _ = xquery
                    ? XQueryCompiler.Compile(query).Evaluate(context)
                    : XPathExpression.TryCompile(query, XPathStaticContext.Default).Expression!.Evaluate(context);
            }
            catch (XPathException failure)
            {
                code = failure.Diagnostic.Code;
            }

            await Assert.That(code).IsEqualTo(expected);
        }
    }

    [Test]
    [Arguments("for $i in 1 to 100000 return $i")]
    [Arguments("for $i in 1 to 100000 where true() return $i")]
    [Arguments("for $i in 1 to 100000 let $j := $i where $j gt 0 return $j")]
    [Arguments("for $i in 1 to 100000 for $j in 1 to 100000 where $i eq $j return $i")]
    [Arguments("for $i at $p in 1 to 100000 where $p gt 0 return $p")]
    [Arguments("for $i in (1 to 100000)[. gt 0] let $k := $i return $k")]
    public async Task Flwor_WorkBudget_StopsALoopWithTheLimitErrorOfXPath(string query)
    {
        var expected = XPathLimitErrors.WorkBudgetExceeded.ToString();

        await Assert.That(Evaluate(query, xquery: true)).IsEqualTo(expected);
        await Assert.That(Evaluate("for $i in 1 to 100000 return $i", xquery: false)).IsEqualTo(expected);
    }

    [Test]
    public async Task Flwor_WithAWorkBudgetThatSuffices_ReturnsTheValue()
    {
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(1_000) };

        var value = Render(XQueryCompiler.Compile("for $i in 1 to 10 where $i gt 8 return $i").Evaluate(context));

        await Assert.That(value).IsEqualTo("9 10");
        await Assert.That(context.WorkBudget!.Used).IsGreaterThan(9);
    }

    [Test]
    public void Flwor_WithACancelledToken_ObservesTheCancellation()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();

        foreach (
            var query in new[]
            {
                "for $i in 1 to 5000 where true() return $i",
                "for $i in 1 to 5000 let $j := $i return $j",
                "for $i in 1 to 5000 for $j in 1 to 2 return $j",
                "for $i at $p in 1 to 5000 where $p gt 0 return $i",
            }
        )
        {
            var program = XQueryCompiler.Compile(query);
            using var context = new XPathEvaluationContext { CancellationToken = source.Token };

            _ = Assert.Throws<OperationCanceledException>(() => program.Evaluate(context));
        }
    }

    [Test]
    public async Task Flwor_ResultLargerThanTheSequenceLimit_RaisesTheLimitError()
    {
        var program = XQueryCompiler.Compile(
            "for $i in 1 to 1000 for $j in 1 to 1000 for $k in 1 to 1000 let $l := $k return $l"
        );
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(long.MaxValue) };

        var failure = Assert.Throws<XPathException>(() => program.Evaluate(context));

        await Assert.That(failure!.Diagnostic.Code).IsEqualTo(XPathLimitErrors.SequenceSizeExceeded.ToString());
    }

    [Test]
    public async Task Flwor_ManyClauses_AreBoundedByTheRecursionDepthLimit()
    {
        var chain = new StringBuilder();
        for (var i = 0; i < 20_000; i++)
        {
            _ = chain.Append("let $v").Append(i).Append(" := 1 ");
        }

        var (_, deepCode) = Run(chain + "return $v0");
        var shallow = new StringBuilder();
        for (var i = 0; i < 30; i++)
        {
            _ = shallow.Append("let $v").Append(i).Append(" := ").Append(i).Append(' ');
        }

        await Assert.That(deepCode).IsEqualTo(XPathLimitErrors.RecursionDepthExceeded.ToString());
        await Assert.That(Run(shallow + "return $v29")).IsEqualTo(("29", string.Empty));
    }

    [Test]
    public async Task Flwor_TheVariablesAreNotLeftBehindByAFailingEvaluation()
    {
        var program = XQueryCompiler.Compile("for $i in 1 to 3 let $j := $i div ($i - 2) where $j gt 0 return $i");
        using var context = new XPathEvaluationContext();

        var first = Assert.Throws<XPathException>(() => program.Evaluate(context));
        var second = Assert.Throws<XPathException>(() => program.Evaluate(context));

        await Assert.That(first!.Diagnostic.Code).IsEqualTo(second!.Diagnostic.Code);
        await Assert.That(context.Variables.TryGet(new XPathQName(string.Empty, "i"), out _)).IsFalse();
        await Assert.That(context.Variables.TryGet(new XPathQName(string.Empty, "j"), out _)).IsFalse();
    }

    // Runs a query under a small work budget and returns the error code, or the value when it ends without one.
    private static string Evaluate(string query, bool xquery)
    {
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(10_000) };
        try
        {
            if (xquery)
            {
                return Render(XQueryCompiler.Compile(query).Evaluate(context));
            }

            var compiled = XPathExpression.TryCompile(query, XPathStaticContext.Default);
            return Render(compiled.Expression!.Evaluate(context));
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code;
        }
    }
}
