namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Flow;

using System.Threading;
using System.Threading.Tasks;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>The variables of one <see langword="for"/> binding of XPath 4.0 have distinct names, else XQST0089 (#3517).</summary>
public class ForDistinctNamesTests
{
    [Test]
    [Arguments("for $v at $v in (1, 2) return $v")]
    [Arguments("for $v at $Q{}v in (1, 2) return $v")]
    [Arguments("for key $k at $k in map {} return ()")]
    [Arguments("for value $v at $v in map {} return ()")]
    [Arguments("for key $k value $k in map {} return ()")]
    [Arguments("for key $k value $v at $k in map {} return ()")]
    [Arguments("for key $k value $v at $v in map {} return ()")]
    [Arguments("for member $m at $m in [1] return $m")]
    public async Task DuplicateName_IsAStaticError(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XQST0089");
    }

    [Test]
    [Arguments("for $v in (1, 2), $v in ($v + 1) return $v")]
    [Arguments("for $v at $p in (1, 2) return $p")]
    [Arguments("for key $k value $v at $p in map { 'a': 1 } return $v")]
    public async Task DistinctOrRebound_IsLegal(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsNotEmpty();
    }
}
