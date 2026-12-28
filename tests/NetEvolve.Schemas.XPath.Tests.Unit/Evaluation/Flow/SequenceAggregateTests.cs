namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Flow;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

/// <summary>
/// <c>fn:count</c>, <c>fn:exists</c> and <c>fn:empty</c> over the comma operator read the operands one by one, so the concatenation is never
/// built and is not charged against the sequence size limit (#3055).
/// </summary>
public class SequenceAggregateTests
{
    [Test]
    [Arguments("count((1, 2, 3))", "integer:3")]
    [Arguments("count(((), 1 to 10, (), 'a'))", "integer:11")]
    [Arguments("count(((), ()))", "integer:0")]
    [Arguments("exists(((), ()))", "boolean:false")]
    [Arguments("exists(((), 1 to 10))", "boolean:true")]
    [Arguments("empty(((), ()))", "boolean:true")]
    [Arguments("empty((1, ()))", "boolean:false")]
    public async Task GivesTheResultOfTheConcatenation(string expression, string expected) =>
        await Assert.That(Run(expression, XPathLimits.Default)).IsEqualTo(expected);

    [Test]
    [Arguments("count((0, 1 to 3, 0))", "integer:5")]
    [Arguments("exists((0, 1 to 3, 0))", "boolean:true")]
    [Arguments("empty((0, 1 to 3, 0))", "boolean:false")]
    public async Task DoesNotBuildTheConcatenation(string expression, string expected)
    {
        var limits = XPathLimits.Default.WithMaxSequenceSize(3);

        await Assert.That(Run(expression, limits)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("count((1, xs:integer('x')))")]
    [Arguments("exists((1, xs:integer('x')))")]
    [Arguments("empty((1, xs:integer('x')))")]
    public async Task EveryOperandIsEvaluated(string expression) =>
        await Assert.That(Run(expression, XPathLimits.Default)).IsEqualTo("error:FORG0001");

    private static string Run(string expression, XPathLimits limits)
    {
        var compiled = XPathEngine.TryCompile(
            expression,
            expression,
            null,
            XPathEngine.AllSlots,
            XPathOptimizations.All
        );
        using var context = new XPathEvaluationContext();
        context.Limits = limits;
        try
        {
            return SequencesHarness.Show(compiled.Expression!.Compiled.Evaluate(context));
        }
        catch (XPathException failure)
        {
            return $"error:{failure.Diagnostic.QName.LocalName}";
        }
    }
}
