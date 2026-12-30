namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.Count;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>The <c>count</c> clause of the FLWOR expression (XQuery 3.0, section 3.12.5): it binds the one-based position of the tuple in the stream.</summary>
public class CountClauseTests
{
    [Test]
    [Arguments("for $i in ('a', 'b', 'c') count $c return $c", "1 2 3")]
    [Arguments("for $i in ('a', 'b', 'c') count $c return concat($i, $c)", "a1 b2 c3")]
    [Arguments("for $i in () count $c return $c", "")]
    [Arguments("for $i in (1, 2, 3, 4) where $i mod 2 eq 0 count $c return $c", "1 2")]
    [Arguments("for $i in (1, 2, 3, 4) count $c where $i mod 2 eq 0 return $c", "2 4")]
    [Arguments("for $i in (3, 1, 2) count $c order by $i return $c", "2 3 1")]
    [Arguments("for $i in (3, 1, 2) order by $i count $c return ($i, $c)", "1 1 2 2 3 3")]
    [Arguments("for $a in (1, 2) for $b in (1, 2) count $c return $c", "1 2 3 4")]
    [Arguments("for $a in (1, 2) count $c for $b in (1, 2) return ($c, $b)", "1 1 1 2 2 1 2 2")]
    [Arguments("for $a in (1, 2) count $c for $b in (1, 2) count $d return ($c, $d)", "1 1 1 2 2 3 2 4")]
    [Arguments("for $a in (1, 2) count $c count $d return ($c, $d)", "1 1 2 2")]
    [Arguments("let $x := 'v' count $c return ($x, $c)", "v 1")]
    [Arguments("for $i allowing empty in () count $c return $c", "1")]
    [Arguments("for $i in (5, 6) count $i return $i", "1 2")]
    [Arguments("for $i in (5, 6) count $c let $d := $c * 10 return $d", "10 20")]
    [Arguments("for $i in (1, 2) count $c return (for $j in (7, 8) count $c return $c, $c)", "1 2 1 1 2 2")]
    public async Task Count_BindsThePositionOfTheTuple(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Count_VariableIsAnInteger() =>
        await Assert
            .That(Run30("for $i in ('a') count $c return $c instance of xs:integer"))
            .IsEqualTo(("true", string.Empty));

    [Test]
    public async Task Count_EachEvaluationStartsAtOne()
    {
        var compiled = XQueryCompiler.TryCompile("for $i in ('a', 'b') count $c return $c", version: XQueryVersion.V30);
        using var context = new XPathEvaluationContext();

        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("1 2");
        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("1 2");
    }

    [Test]
    [Arguments("for $i in (1) count $c return $c")]
    [Arguments("for $i in (1) count $c where true() return $c")]
    public async Task Count_UnderVersion10_RaisesXPST0003(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("for $i in (1) count return $i")]
    [Arguments("for $i in (1) count c return $i")]
    [Arguments("for $i in (1) count $c as xs:integer return $i")]
    [Arguments("for $i in (1) count $c, $d return $i")]
    [Arguments("for $i in (1) count $ return $i")]
    public async Task Count_BrokenSyntax_RaisesXPST0003(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("for $i in (1) count $c return $d", "XPST0008")]
    [Arguments("for $i in (1) return $c", "XPST0008")]
    public async Task Count_VariableScope_EndsWithTheFlwor(string query, string code) =>
        await Assert.That(Run30(query).Code).IsEqualTo(code);

    [Test]
    [Arguments("let $count := 1 return $count", "1")]
    [Arguments("for $count in (1, 2) return $count", "1 2")]
    [Arguments("for $i in (count(1), 2) return $i", "1 2")]
    [Arguments("for $i in (1, 2) return count($i)", "1 1")]
    public async Task Count_AsAName_IsStillAnElementOrFunctionName(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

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
