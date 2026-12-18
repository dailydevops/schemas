namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

/// <summary>The array functions that drop members build the result array once, without a staging list (#2585).</summary>
public class ArrayBodyAllocationTests
{
    // Bounds sit between the measured allocation of the staging-list version and of the single-array version (net10.0).
    [Test]
    [Arguments("array:size(array:remove(array { 1 to 2000 }, 1))", 250_000)]
    [Arguments("array:size(array:filter(array { 1 to 2000 }, function($m) { true() }))", 650_000)]
    public async Task Dropping_Members_AllocatesNoStagingList(
        string expression,
        long maxBytes,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = ArrayFixture.TryCompile(expression, XPathVersion.V31, out _)!;
        var measured = AllocationAssert.Measure(
            () =>
            {
                using var context = new XPathEvaluationContext();
                _ = compiled.Evaluate(context);
            },
            warmups: 50,
            repeats: 20
        );

        await Assert.That(measured).IsLessThanOrEqualTo(maxBytes);
    }
}
