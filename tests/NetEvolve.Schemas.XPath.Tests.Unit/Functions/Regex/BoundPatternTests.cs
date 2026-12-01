namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Regex;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Regex;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;

/// <summary>
/// A literal pattern and literal flags of <c>matches</c>, <c>replace</c>, and <c>tokenize</c> are compiled when the expression is
/// compiled; a computed or invalid pattern keeps the evaluation-time path, so the results and the error timing stay as they were.
/// </summary>
public class BoundPatternTests
{
    private static XPathStaticContext Statics(PatternCache cache) =>
        ApiFixture
            .Builder()
            .WithLibrary(
                new XPathFunctionLibrary(
                    "bound-test",
                    [new MatchesFunction(cache), new ReplaceFunction(cache), new TokenizeFunction(cache)]
                )
            )
            .Build();

    [Test]
    [Arguments("matches('xabcx', 'b+c')", "true", 1)]
    [Arguments("matches('xabcx', 'B+C', 'i')", "true", 1)]
    [Arguments("matches('xabcx', 'B+C', '')", "false", 1)]
    [Arguments("replace('xabcx', 'b+c', '-')", "xa-x", 1)]
    [Arguments("replace('xabcx', 'B+C', '-', 'i')", "xa-x", 1)]
    [Arguments("tokenize('xabcx', 'b+c')", "xa|x", 1)]
    [Arguments("tokenize('xabcx', 'B+C', 'i')", "xa|x", 1)]
    [Arguments("matches((), 'a*b')", "false", 1)]
    [Arguments("matches(('a'), 'a')", "true", 1)]
    public async Task ALiteralPattern_IsCompiledWithTheExpression(string expression, string expected, int compilations)
    {
        var cache = new PatternCache();
        var compiled = ApiFixture.Compile(expression, Statics(cache));

        await Assert.That(cache.Compilations).IsEqualTo(compilations);

        using var context = new XPathEvaluationContext();
        for (var i = 0; i < 3; i++)
        {
            await Assert.That(ApiFixture.Render(compiled.Evaluate(context))).IsEqualTo(expected);
        }

        await Assert.That(cache.Compilations).IsEqualTo(compilations);
    }

    [Test]
    [Arguments("matches('a', concat('a', ''))")]
    [Arguments("matches('a', 'a', concat('', 'i'))")]
    [Arguments("replace('a', concat('a', ''), 'b')")]
    [Arguments("tokenize('a', concat('a', ''))")]
    public async Task AComputedPatternOrFlag_IsNotCompiledWithTheExpression(string expression)
    {
        var cache = new PatternCache();
        _ = ApiFixture.Compile(expression, Statics(cache));

        await Assert.That(cache.Compilations).IsEqualTo(0);
    }

    [Test]
    [Arguments("matches('a', '(')", "error:FORX0002")]
    [Arguments("matches('a', 'a', 'z')", "error:FORX0001")]
    [Arguments("replace('a', 'a*', 'b')", "error:FORX0003")]
    [Arguments("replace('a', 'a', '$', '')", "error:FORX0004")]
    [Arguments("tokenize('a', 'a*')", "error:FORX0003")]
    [Arguments("matches((1, 2), 'a')", "error:XPTY0004")]
    public async Task AnErrorOfALiteralCall_IsRaisedByTheEvaluationNotTheCompilation(string expression, string expected)
    {
        var cache = new PatternCache();
        var statics = Statics(cache);

        // The expression compiles; only its evaluation fails.
        _ = ApiFixture.Compile(expression, statics);
        var rendered = ApiFixture.Run(expression, statics: statics);

        await Assert.That(rendered).IsEqualTo(expected);
    }
}
