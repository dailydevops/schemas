namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;

/// <summary>The array functions that copy the whole array charge the copied members to the work budget (#1931).</summary>
public class ArrayCopyBudgetTests
{
    [Test]
    [Arguments("array:size(array:fold-left(array { 1 to 300 }, [], array:append#2))")]
    [Arguments(
        "array:size(array:fold-left(array { 1 to 300 }, array { 1 to 300 }, function($a, $m) { array:put($a, 1, $m) }))"
    )]
    [Arguments(
        "array:size(array:fold-left(array { 1 to 300 }, [0], function($a, $m) { array:insert-before($a, 1, $m) }))"
    )]
    public async Task Folding_WithCopyingFunctions_ExhaustsASmallWorkBudget(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = ArrayFixture.TryCompile(expression, XPathVersion.V31, out _)!;
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(5_000) };
        var exception = await Assert.That(() => compiled.Evaluate(context)).Throws<XPathException>();

        await Assert.That(exception!.Diagnostic.QName).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded);
    }
}
