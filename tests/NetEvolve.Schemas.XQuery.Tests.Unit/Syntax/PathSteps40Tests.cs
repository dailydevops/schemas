namespace NetEvolve.Schemas.XQuery.Tests.Unit.Syntax;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// The grammar of path steps under XQuery 4.0: a lone slash that meets <c>&lt;</c> is the root followed by the comparison operator, not the start of
/// a step with a direct constructor (#3590), and a map constructor is a step of a path expression (#3593). XQuery 3.1 and lower keep their grammar.
/// </summary>
public class PathSteps40Tests
{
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

    [Test]
    [Arguments("count(document { <a>7</a> }/.[/ < 5])", "0")]
    [Arguments("count(document { <a>7</a> }/.[/ < 9])", "1")]
    [Arguments("count(document { <a>7</a> }/.[/<9])", "1")]
    [Arguments("count(document { <a>7</a> }/.[/ < a])", "0")]
    [Arguments("count(document { <a>7</a> }/.[/ < /a])", "0")]
    [Arguments("count(document { <a>7</a> }/.[/<a div 3])", "0")]
    [Arguments("count(document { <a>7</a> }/.[/<a * 3])", "1")]
    [Arguments("declare variable $var := document { <a>123</a> }; count($var[/<a])", "0")]
    [Arguments("declare variable $var := document { <a>123</a> }; count($var[/<a div 3])", "0")]
    public async Task LoneSlash_BeforeLessThan_IsTheRootOfAComparisonUnderVersion40(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("count(document { <a>7</a> }/.[/ < 5])")]
    [Arguments("count(document { <a>7</a> }/.[/<a div 3])")]
    [Arguments("declare variable $var := document { <a>123</a> }; count($var[/<a])")]
    public async Task LoneSlash_BeforeLessThan_IsStillAStaticErrorBeforeVersion40(string query)
    {
        await Assert.That(RunAt(query, XQueryVersion.V10).Code).IsEqualTo("XPST0003");
        await Assert.That(RunAt(query, XQueryVersion.V30).Code).IsEqualTo("XPST0003");
        await Assert.That(RunAt(query, XQueryVersion.V31).Code).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("count(document { <a>7</a> }/.[/<a/>])", "1")]
    [Arguments("count(document { <a>7</a> }/.[/<a x=\"3\"/>])", "1")]
    [Arguments("count(document { <a>7</a> }/.[/<a x='3' y=\"4\"></a>])", "1")]
    [Arguments("declare variable $var := document { <a>123</a> }; count($var[/<a/>])", "1")]
    [Arguments("declare variable $var := document { <a>123</a> }; count($var[/<a div=\"3\"/>])", "1")]
    public async Task LoneSlash_BeforeADirectElementConstructor_StillStartsAStepUnderVersion40(
        string query,
        string expected
    ) => await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    // A "<" behind the slash that is not the start tag of a direct element is a comparison, so the rest is no valid expression.
    [Test]
    [Arguments("count(document { <a/> }/.[/<a b])")]
    [Arguments("count(document { <a/> }/.[/<a b =])")]
    [Arguments("count(document { <a/> }/.[/<a b=1])")]
    [Arguments("count(document { <a/> }/.[/<a b=\"x])")]
    [Arguments("count(document { <a/> }/.[/<a b=\"x\"c/>])")]
    [Arguments("count(document { <a/> }/.[/<a b='x' ])")]
    [Arguments("count(document { <a/> }/.[/<a ")]
    [Arguments("count(document { <a/> }/.[/<a")]
    [Arguments("count(document { <a/> }/.[/<")]
    public async Task LoneSlash_BeforeAnIncompleteStartTag_IsAComparisonAndSoASyntaxError(string query) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("count(document { <a/> }/<b/>)")]
    [Arguments("count(<r><a/></r>/(/<a/>))")]
    public async Task LoneSlash_BeforeADirectConstructorBeforeVersion40_KeepsItsMeaning(string query)
    {
        // The grammar of XQuery 3.1 stays: the step after the slash is read, so the outcome does not depend on the new rule.
        var before = RunAt(query, XQueryVersion.V31);
        await Assert.That(RunAt(query, XQueryVersion.V30)).IsEqualTo(before);
    }

    [Test]
    [Arguments("count(<a><b/><b/></a>/b/map { 'n': name(.) })", "2")]
    [Arguments("string((<a/>/map { 'k': 'v' })?k)", "v")]
    [Arguments("string-join(<a><b>x</b><b>y</b></a>/b/map { 'k': string(.) } ! ?k, '')", "xy")]
    [Arguments("declare namespace b = 'http://b.com'; map:size(<a><b:b>x</b:b></a>/map { 'k': 1 })", "1")]
    [Arguments("declare namespace a = 'http://a.com'; map:size(<a><a:b>x</a:b></a>/map { self::a:b })", "0")]
    public async Task MapConstructor_AsAStep_IsEvaluatedForEachItemUnderVersion40(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task MapConstructor_WithAnExprSingleEntry_AsAStep_RaisesTheTypeErrorOfTheOperand() =>
        await Assert
            .That(
                RunAt(
                    "declare namespace b = 'http://b.com'; map:size(<a><b:b>x</b:b></a>/map { b:b })",
                    XQueryVersion.V40
                ).Code
            )
            .IsEqualTo("XPTY0004");
}
