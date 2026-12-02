namespace NetEvolve.Schemas.XPath.Tests.Unit.Limits;

using NetEvolve.Schemas.XPath.Errors;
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
        var expression = "//a[" + chain + suffix + "]";

        var compiled = LimitsFixture.Compile(expression, XPathLimits.Default, out var diagnostic);

        await Assert.That(compiled).IsNull();
        await Assert.That(diagnostic.Code).IsEqualTo(XPathLimitErrors.RecursionDepthExceeded);
    }

    [Test]
    public async Task ShortChainInAPredicate_StillCompiles(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = LimitsFixture.Compile("//a[@x=1 or @x=2 or @x=3]", XPathLimits.Default, out _);

        await Assert.That(compiled).IsNotNull();
    }
}
