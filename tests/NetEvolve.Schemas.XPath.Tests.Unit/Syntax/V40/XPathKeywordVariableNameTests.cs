namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arrow;

/// <summary>A word behind <c>$</c> is a variable name, even when it is a keyword and <c>(</c> or <c>{</c> follows.</summary>
public class XPathKeywordVariableNameTests
{
    [Test]
    [Arguments("let $function := upper-case#1 return $function('a')", XPathVersion.V31)]
    [Arguments("let $function := upper-case#1 return $function('a')", XPathVersion.V40)]
    [Arguments("let $function := upper-case#1 return $ function ('a')", XPathVersion.V40)]
    [Arguments("let $if := upper-case#1 return $if('a')", XPathVersion.V31)]
    [Arguments("let $fn := upper-case#1 return $fn('a')", XPathVersion.V40)]
    [Arguments("let $function := upper-case#1 return function($x) { $function($x) }('a')", XPathVersion.V40)]
    public async Task Evaluate_CallOfAVariableNamedLikeAKeyword_CallsTheFunction(
        string expression,
        XPathVersion version
    )
    {
        var compiled = ArrowFixture.TryCompile(expression, version, out _);
        using var context = new XPathEvaluationContext();

        await Assert.That(compiled).IsNotNull();
        await Assert.That(ArithmeticFixture.Describe(compiled!.Evaluate(context))).IsEqualTo("string:A");
    }
}
