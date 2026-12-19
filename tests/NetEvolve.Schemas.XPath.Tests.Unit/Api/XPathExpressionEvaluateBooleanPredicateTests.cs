namespace NetEvolve.Schemas.XPath.Tests.Unit.Api;

using System;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Xdm.Values;

// Paths with predicates: EvaluateBoolean equals the effective boolean value of Evaluate, whether or not a predicate can select by position.
public class XPathExpressionEvaluateBooleanPredicateTests
{
    private const string Document =
        "<inv>"
        + "<line id=\"1\"><item><tax><code>S</code></tax><qty>7</qty></item></line>"
        + "<line id=\"2\"><item><tax><code>Z</code></tax><qty>3</qty></item></line>"
        + "<line id=\"3\"><sub><line id=\"4\"><item><tax><code>S</code></tax></item></line></sub></line>"
        + "<n>5</n>"
        + "</inv>";

    private static readonly XPathQName X = new(string.Empty, "x");
    private static readonly XPathQName Y = new(string.Empty, "y");

    private static readonly string[] Expressions =
    [
        "//line[item/tax/code='S']",
        "//line[item/tax/code='Q']",
        "//line[item/qty>5]",
        "//line[item/qty>50]",
        "//line[item/tax/code='S'][item/qty>5]",
        "//line[item/tax/code='S'][item/qty>50]",
        "//line[item/tax/code='Z' and item/qty>5]",
        "//line[item/tax/code='Z' or item/qty>5]",
        "//line[2]",
        "//line[5]",
        "//line[0]",
        "//line[1.0]",
        "//line[1.5]",
        "//line[position()=2]",
        "//line[position()=3]",
        "//line[position()>1]",
        "//line[last()]",
        "//line[last()>2]",
        "//line[position()=last()]",
        "//line[number(@id)=position()]",
        "//line[@id=position()]",
        "//line[1][item]",
        "//line[item][1]",
        "//line[item][2]",
        "//line[item][3]",
        "//line[item/tax][last()]",
        "//line[$x]",
        "//line[$y]",
        "//line[string($y)]",
        "//line[line]",
        "//line[sub]",
        "//line[.//line[@id='4']]",
        "//line[not(item)]",
        "//line[not(item) and not(sub)]",
        "//line[item and sub]",
        "//line[item or sub]",
        "//line[count(item)=1]",
        "//line[count(item)=2]",
        "//line[exists(sub)]",
        "//line[empty(item)]",
        "//line[string-length(@id)=1]",
        "//line[contains(@id,'4')]",
        "//line[contains(@id,'9')]",
        "//line[@id]",
        "//line[@id='9']",
        "//line[true()]",
        "//line[false()]",
        "//line[boolean(item)]",
        "//line[sum(item/qty)>5]",
        "//line[sum(item/qty)>50]",
        "//line[item[tax[code='S']]]",
        "//line[item[qty>5][tax]]",
        "//line[item[qty>50][tax]]",
        "//line[sub/line[item/tax/code='S']]",
        "//line[sub/line[item/tax/code='Z']]",
        "//line[(item)]",
        "//line[()]",
        "//line[(1, 2)]",
        "//line[xs:date('2020-01-01')]",
        "//line[@id = (1, 4)]",
        "//line[concat(@id, 'x') = '2x']",
        "//line[string(@id) = '2']",
        "//line[ancestor::line]",
        "//line[ancestor::line][2]",
        "//line[preceding-sibling::line]",
        "//line[following-sibling::n]",
        "/inv/line[2]/item",
        "/inv/line[3]/item",
        "/inv/line[item/tax/code='Z']/item/qty",
        "/inv/line[item/tax/code='Q']/item/qty",
        "//line[item]/item[tax/code='S']",
        "//line[item]/item[tax/code='Q']",
        "//line[item/qty>5]/sub",
        "//line[item/qty>5]/item/tax",
        "//line/item[qty>5]/tax[code='S']",
        "//line/item[qty>50]/tax[code='S']",
        "//line[@id='3']/sub/line[@id='4']",
        "//line[@id='3']/sub/line[@id='9']",
        "//line[@id='1']/following::line",
        "//line[@id='1']/preceding::line",
        "//line[@id='4']/ancestor::line[@id='3']",
        "//line[@id='4']/ancestor::line[1]",
        "//line[@id='4']/ancestor::line[2]",
        "//item[../@id='2']",
        "//item[../@id='7']",
        "//code[.='S'][2]",
        "//code[.='S'][3]",
        "//code[.='S'][last()]",
        "//*[self::code and .='Z']",
        "//*[self::code and .='Q']",
        "//line[@id='3']//line[item]",
        "//line[@id='1']//line[item]",
        "//line[2]/item[tax]",
        "//line[2]/item[qty>50]",
        "descendant::line[@id='4']",
        "//line[item/tax/code='S'] = //line[@id='4']",
        "//line[item/tax/code='S'] and //line[@id='9']",
        "//line[item/tax/code='Q'] or //line[@id='4']",
        "not(//line[item/tax/code='Q'])",
        "if (//line[item/qty>5]) then 1 else 0",
        "some $l in //line[item] satisfies $l/@id = '2'",
        "//line[$x = position()]",
        "//line[. = '']",
        "//line[. = 'S']",
        "//line[string(.) = 'S7']",
    ];

    private static XPathExpression Compile(string text) =>
        ApiFixture.Compile(text, ApiFixture.Builder().WithVariable(X).WithVariable(Y).Build());

    private static XPathEvaluationContext CreateContext(string xml = Document)
    {
        var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(xml)));
        context.Variables.Set(X, XdmItem.FromInteger(2));
        context.Variables.Set(Y, XdmItem.FromString("a"));
        return context;
    }

    private static string Reference(XPathExpression expression, XPathEvaluationContext context)
    {
        try
        {
            return XPathAtomization.EffectiveBooleanValue(expression.Evaluate(context)) ? "true" : "false";
        }
        catch (XPathException failure)
        {
            return $"error:{failure.Diagnostic.Code}";
        }
    }

    private static string Actual(XPathExpression expression, XPathEvaluationContext context)
    {
        try
        {
            return expression.EvaluateBoolean(context) ? "true" : "false";
        }
        catch (XPathException failure)
        {
            return $"error:{failure.Diagnostic.Code}";
        }
    }

    [Test]
    public async Task EvaluateBoolean_PathsWithPredicates_EqualTheEffectiveBooleanValueOfEvaluate()
    {
        using var context = CreateContext();
        var sawTrue = false;
        var sawFalse = false;
        var sawError = false;

        foreach (var text in Expressions)
        {
            var expression = Compile(text);
            var expected = Reference(expression, context);

            await Assert.That(Actual(expression, context)).IsEqualTo(expected).Because(text);

            sawTrue |= expected == "true";
            sawFalse |= expected == "false";
            sawError |= expected.StartsWith("error:", StringComparison.Ordinal);
        }

        await Assert.That(sawTrue && sawFalse && sawError).IsTrue();
    }

    [Test]
    public async Task EvaluateBoolean_RelativePathsFromAnElement_EqualTheEffectiveBooleanValueOfEvaluate()
    {
        using var context = CreateContext();
        var element = Compile("/inv").Evaluate(context)[0];
        context.SetContextItem(element);

        foreach (
            var text in new[]
            {
                "line[item]",
                "line[2]",
                "line[last()]",
                "line[item/qty>50]",
                "./line[@id='3']/sub",
                ".//line[@id='4']",
                ".//line[@id='9']",
                "line[item]/item[tax]",
                "n[. = 5]",
                "n[. = 6]",
                "n[5]",
                "../inv/line[@id='2']",
            }
        )
        {
            var expression = Compile(text);

            await Assert.That(Actual(expression, context)).IsEqualTo(Reference(expression, context)).Because(text);
        }
    }

    [Test]
    public async Task EvaluateBoolean_PredicateErrorBeforeTheFirstMatch_RaisesLikeEvaluate()
    {
        using var context = CreateContext("<r><a>x</a><a>1</a><a>2</a></r>");

        foreach (var text in new[] { "//a[xs:integer(.) = 1]", "//a[xs:integer(.) = 9]", "/r/a[xs:integer(.) > 0]" })
        {
            var expression = Compile(text);

            await Assert.That(Reference(expression, context)).IsEqualTo("error:FORG0001");
            await Assert.That(Actual(expression, context)).IsEqualTo("error:FORG0001").Because(text);
        }
    }

    [Test]
    public async Task EvaluateBoolean_PredicateErrorAfterTheLastMatchCandidate_RaisesWhenNothingMatches()
    {
        using var context = CreateContext("<r><a>1</a><a>2</a><a>x</a></r>");
        var expression = Compile("//a[xs:integer(.) = 9]");

        await Assert.That(Reference(expression, context)).IsEqualTo("error:FORG0001");
        await Assert.That(Actual(expression, context)).IsEqualTo("error:FORG0001");
    }

    // XPath 2.0, 2.3.4: a processor need not evaluate what the effective boolean value does not depend on, so an error in a node after
    // a match may or may not surface. The answer is never false.
    [Test]
    public async Task EvaluateBoolean_PredicateErrorAfterAMatch_IsTrueOrTheError()
    {
        using var context = CreateContext("<r><a>1</a><a>x</a></r>");

        foreach (var text in new[] { "//a[xs:integer(.) = 1]", "/r/a[xs:integer(.) = 1]" })
        {
            var actual = Actual(Compile(text), context);

            await Assert.That(actual is "true" or "error:FORG0001").IsTrue().Because(text);
        }
    }

    [Test]
    public async Task EvaluateBoolean_FocusIsRestoredAfterAPathWithPredicates()
    {
        using var context = CreateContext();
        var before = context.ContextItem!.Value;

        _ = Compile("//line[item/tax/code='S']").EvaluateBoolean(context);
        _ = Compile("//line[item/tax/code='Q']").EvaluateBoolean(context);
        _ = Compile("//line[@id='3']//line[item[qty>50]]").EvaluateBoolean(context);

        await Assert.That(context.ContextItem!.Value.Equals(before)).IsTrue();
        await Assert.That(Compile("count(//line)").EvaluateBoolean(context)).IsTrue();
    }

    [Test]
    public async Task EvaluateBoolean_AnExpressionReusedAcrossDocuments_FollowsEachDocument()
    {
        var expression = Compile("//line[item/tax/code='S']");
        using var first = CreateContext("<inv><line><item><tax><code>S</code></tax></item></line></inv>");
        using var second = CreateContext("<inv><line><item><tax><code>Z</code></tax></item></line></inv>");

        await Assert.That(expression.EvaluateBoolean(first)).IsTrue();
        await Assert.That(expression.EvaluateBoolean(second)).IsFalse();
        await Assert.That(expression.EvaluateBoolean(first)).IsTrue();
    }

    [Test]
    public async Task EvaluateBoolean_PredicatePathOverManyNodes_StopsAtTheFirstMatchAndAllocatesNothingPerNode()
    {
        var xml = new StringBuilder("<r>");
        for (var i = 0; i < 500; i++)
        {
            _ = xml.Append("<a><b>S</b></a>");
        }

        _ = xml.Append("</r>");
        var expression = Compile("//a[b = 'S']");
        using var context = CreateContext(xml.ToString());

        var evaluate = AllocationAssert.Measure(() =>
            _ = XPathAtomization.EffectiveBooleanValue(expression.Evaluate(context))
        );

        await Assert.That(evaluate).IsGreaterThan(10_000);
        AllocationAssert.AtMost(1_024, () => _ = expression.EvaluateBoolean(context));
        await Assert.That(expression.EvaluateBoolean(context)).IsTrue();
    }
}
