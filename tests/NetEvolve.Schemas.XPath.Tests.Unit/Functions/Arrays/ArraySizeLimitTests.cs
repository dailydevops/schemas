namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The functions that build arrays honor the sequence size limit with its coded error instead of allocating without bound (#1929).</summary>
public class ArraySizeLimitTests
{
    private static readonly XPathLimits Small = XPathLimits.Default.WithMaxSequenceSize(5);

    [Test]
    [Arguments("array:join((1 to 3) ! array { 1 to 3 })")]
    [Arguments("array:join((array { 1 to 3 }, array { 1 to 3 }))")]
    [Arguments("array:append(array { 1 to 5 }, 6)")]
    [Arguments("array:insert-before(array { 1 to 5 }, 1, 6)")]
    public async Task BuildingAnArrayBeyondTheLimit_RaisesTheSequenceSizeError(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(CodeUnder(expression)).IsEqualTo("XP0004");
    }

    [Test]
    [Arguments("array:size(array:join((array { 1 to 3 }, array { 1 to 2 })))", "integer:5")]
    [Arguments("array:size(array:append(array { 1 to 4 }, 5))", "integer:5")]
    [Arguments("array:size(array:insert-before(array { 1 to 4 }, 1, 5))", "integer:5")]
    [Arguments("array:size(array { 1 to 5 })", "integer:5")]
    public async Task BuildingAnArrayWithinTheLimit_Succeeds(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = ArrayFixture.TryCompile(expression, XPathVersion.V31, out _)!;
        using var context = new XPathEvaluationContext { Limits = Small };

        await Assert.That(ArithmeticFixture.Describe(compiled.Evaluate(context))).IsEqualTo(expected);
    }

    private static string CodeUnder(string expression)
    {
        var compiled = ArrayFixture.TryCompile(expression, XPathVersion.V31, out var diagnostic);
        if (compiled is null)
        {
            return diagnostic.QName.LocalName;
        }

        using var context = new XPathEvaluationContext { Limits = Small };
        try
        {
            _ = compiled.Evaluate(context);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }
}
