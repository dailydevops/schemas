namespace NetEvolve.Schemas.XPath.Tests.Unit.Limits;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Limits;

/// <summary>A long operator chain inside a predicate is rejected by the depth limit before the path optimizer recurses over it.</summary>
public class PredicateOperatorChainDepthTests
{
    private const int Terms = 50_000;

    [Test]
    [Arguments(" or ", "@x=", "")]
    [Arguments(" and ", "@x=", "")]
    [Arguments("+", "", " = 1")]
    public async Task LongChainInAPredicate_ReportsTheRecursionDepth_InsteadOfOverflowingTheStack(
        string op,
        string termPrefix,
        string suffix,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var chain = string.Join(op, Enumerable.Range(1, Terms).Select(i => termPrefix + i));

        var result = XPathExpression.TryCompile("//a[" + chain + suffix + "]");

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Diagnostic.Code).IsEqualTo(XPathLimitErrors.RecursionDepthExceeded.ToString());
    }

    [Test]
    public async Task ShallowPredicate_StillCompiles(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = XPathExpression.TryCompile("//a[@x=1 or @x=2 or @x=3]");

        await Assert.That(result.Success).IsTrue();
    }
}
