namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.Members;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>The <c>for member</c>, <c>for key</c>, and <c>for value</c> clauses of a FLWOR expression under XQuery 4.0.</summary>
public class ForMemberKeyValueTests
{
    [Test]
    [Arguments("for member $m in [1, 2, 3] return $m", "1 2 3")]
    [Arguments("for member $m in [(1, 2), 3] return count($m)", "2 1")]
    [Arguments("for member $m in [] return 1", "")]
    [Arguments("for member $m as xs:integer in [1, 2] return $m + 1", "2 3")]
    [Arguments("for member $m as xs:integer+ in [(1, 2), 3] return count($m)", "2 1")]
    [Arguments("for member $m at $p in [\"a\", \"b\"] return ($m, $p)", "a 1 b 2")]
    [Arguments("for member $m in [1, 2, 3] where $m gt 1 return $m", "2 3")]
    [Arguments("for member $m in [1, 2] let $d := $m * 2 return $d", "2 4")]
    [Arguments("for member $m in [1, 2] for member $n in [10, 20] return $m + $n", "11 21 12 22")]
    [Arguments("for member $m in [3, 1, 2] order by $m return $m", "1 2 3")]
    [Arguments("for member $m in [1, 2], $i in (10, 20) return $m + $i", "11 21 12 22")]
    [Arguments("for $i in (10, 20), member $m in [1, 2] return $m + $i", "11 12 21 22")]
    [Arguments("for $i in (10, 20), key $k value $v in map { 1: 1 } return $k + $v + $i", "12 22")]
    public async Task ForMember_IteratesTheMembersOfAnArray(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for key $k in map { \"a\": 1 } return $k", "a")]
    [Arguments("for value $v in map { \"a\": 1 } return $v", "1")]
    [Arguments("for key $k value $v in map { \"a\": 1 } return ($k, $v)", "a 1")]
    [Arguments("for key $k in map {} return 1", "")]
    [Arguments("for value $v in map {} return 1", "")]
    [Arguments("for key $k value $v in map {} return 1", "")]
    [Arguments("for key $k as xs:string in map { \"a\": 1 } return $k", "a")]
    [Arguments("for value $v as xs:integer in map { \"a\": 1 } return $v + 1", "2")]
    [Arguments("for value $v as xs:integer+ in map { \"a\": (1, 2) } return count($v)", "2")]
    [Arguments("for key $k at $p in map { 7: 1 } return $p", "1")]
    [Arguments("for key $k value $v in map { 1: 10 } where $v gt 5 return $k", "1")]
    [Arguments("for key $k value $v in map { 1: 10 } let $s := $k + $v return $s", "11")]
    public async Task ForKeyAndValue_IterateTheEntriesOfAMap(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("count(for key $k in map { 1: 1, 2: 2, 3: 3 } return $k)", "3")]
    [Arguments("sum(for value $v in map { 1: 10, 2: 20, 3: 30 } return $v)", "60")]
    public async Task ForKeyAndValue_VisitEveryEntryOnce(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for key $k value $v in map { 1: 10, 2: 20 } order by $k descending return $v", "20 10")]
    [Arguments("for key $k value $v in map { 1: 10, 2: 20 } order by $v return $k", "1 2")]
    public async Task ForKeyValue_FeedsTheTupleStreamToOrderBy(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for member $m in ([1], [2, 3]) return $m", "1 2 3")]
    [Arguments("for member $m at $p in ([1], [2, 3]) return $p", "1 2 3")]
    [Arguments("for member $m in () return $m", "")]
    [Arguments("for key $k in (map { 1: 'a' }, map { 2: 'b' }) return $k", "1 2")]
    [Arguments("for value $v in (map { 1: 'a' }, map { 2: 'b' }) return $v", "a b")]
    [Arguments("for key $k value $v in (map { 2: 3 }, map { 4: 5 }) return $k * $v", "6 20")]
    public async Task ForMemberKeyValue_IteratesSequencesOfArraysAndMaps(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for member $m as xs:double in [1, 2] return $m instance of xs:double", "true true")]
    [Arguments("for member $m as xs:integer in [<a>1</a>, <a>2</a>] return $m + 1", "2 3")]
    [Arguments("for member $m as xs:integer in ([<a>1</a>], [<a>2</a>]) return $m + 1", "2 3")]
    [Arguments(
        "for member $m as array(node()) in [[<a>1</a>], [<a>2</a>]] for member $n as xs:integer in $m return $n + 1",
        "2 3"
    )]
    [Arguments("for key $k as xs:double in map { 1: 'a' } return $k instance of xs:double", "true")]
    [Arguments("for value $v as xs:double in map { 'a': 1 } return $v instance of xs:double", "true")]
    [Arguments("for value $v as xs:integer in map { 'a': <b>5</b> } return $v + 1", "6")]
    [Arguments("for key $k value $v as xs:double in map { 'a': 1 } return $v instance of xs:double", "true")]
    public async Task ForMemberKeyValue_AppliesTheCoercionRulesToTheDeclaredType(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for member $m as xs:integer in [1.5] return $m", "XPTY0004")]
    [Arguments("for value $v as xs:integer in map { 'a': 'b' } return $v", "XPTY0004")]
    [Arguments("for member $m as xs:double in [(1, 2)] return $m", "XPTY0004")]
    public async Task ForMemberKeyValue_CoercionThatFails_RaisesXPTY0004(string query, string code) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo(code);

    [Test]
    [Arguments("for member $m in (1, 2) return $m", "XPTY0004")]
    [Arguments("for member $m in ([1], 2) return $m", "XPTY0004")]
    [Arguments("for member $m in map { 1: 1 } return $m", "XPTY0004")]
    [Arguments("for key $k in [1] return $k", "XPTY0004")]
    [Arguments("for value $v in (1) return $v", "XPTY0004")]
    [Arguments("for member $m as xs:string in [1] return $m", "XPTY0004")]
    [Arguments("for member $m as xs:integer in [(1, 2)] return $m", "XPTY0004")]
    [Arguments("for key $k as xs:integer in map { \"a\": 1 } return $k", "XPTY0004")]
    [Arguments("for value $v as xs:string in map { \"a\": 1 } return $v", "XPTY0004")]
    [Arguments("for key $k value $v as xs:string in map { \"a\": 1 } return $v", "XPTY0004")]
    [Arguments("for member $m at $m in [1] return $m", "XQST0089")]
    [Arguments("for key $k value $k in map { 1: 1 } return $k", "XQST0089")]
    [Arguments("for member $m in [1] return $x", "XPST0008")]
    [Arguments("for member $m in $m return 1", "XPST0008")]
    [Arguments("for member $m in [1] return", "XPST0003")]
    [Arguments("for member $m [1] return 1", "XPST0003")]
    public async Task ForMemberKeyValue_Errors_RaiseTheirCode(string query, string code) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo(code);

    [Test]
    [Arguments("for member $m in [1] return $m")]
    [Arguments("for key $k in map { 1: 1 } return $k")]
    [Arguments("for value $v in map { 1: 1 } return $v")]
    [Arguments("for key $k value $v in map { 1: 1 } return $v")]
    public async Task ForMemberKeyValue_UnderEarlierVersions_IsASyntaxError(string query)
    {
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");
        await Assert.That(RunAt(query, XQueryVersion.V30).Code).IsEqualTo("XPST0003");
        await Assert.That(RunAt(query, XQueryVersion.V31).Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task ForMember_AsOutermostVariableNames_StillWorksAsAnItemBinding() =>
        await Assert
            .That(RunAt("for $member in (1, 2) for $key in (3) return ($member, $key)", XQueryVersion.V40))
            .IsEqualTo(("1 3 2 3", string.Empty));

    [Test]
    [Arguments("for tumbling window $w in 1 to 4 start when true() return count($w)", "1 1 1 1")]
    [Arguments("for sliding window $w in 1 to 3 start when true() end when true() return count($w)", "1 1 1")]
    [Arguments("let $x := 1 for tumbling window $w in 1 to 2 start when true() return $x + count($w)", "2 2")]
    [Arguments("for member $m in [1, 2] for tumbling window $w in 1 to 2 start when true() return $m", "1 1 2 2")]
    public async Task ForMemberKeyValue_UnderXQuery40_LeavesTheWindowClauseToItsParser(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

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
