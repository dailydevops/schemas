namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:distinct-values</c> charges the work budget per item and hashes integers and decimals by their exact value (#1930).</summary>
public class DistinctValuesBudgetTests
{
    [Test]
    public async Task DistinctValues_BeyondTheBudget_EndsInTheCodedDiagnostic(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = ArrayFixture.TryCompile(
            "count(distinct-values(9000000000000000 to 9000000000020000))",
            NetEvolve.Schemas.XPath.Api.XPathVersion.V31,
            out _
        )!;
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(5_000) };
        var exception = await Assert.That(() => compiled.Evaluate(context)).Throws<XPathException>();

        await Assert.That(exception!.Diagnostic.QName).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded);
    }

    [Test]
    [Arguments("count(distinct-values((9000000000000000, 9000000000000001, 9000000000000000)))", "integer:2")]
    [Arguments("count(distinct-values((1, 1.0, 1.00, 2, 2.0)))", "integer:2")]
    [Arguments("count(distinct-values((1, 1.0, xs:float('1'), xs:double('1'), 2)))", "integer:2")]
    [Arguments("count(distinct-values((16777217, xs:float('16777216'))))", "integer:1")]
    [Arguments("count(distinct-values((0.1, 0.10, 1 div 10)))", "integer:1")]
    public async Task DistinctValues_OverNumbers_KeepsTheExactGroups(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Run(expression)).IsEqualTo(expected);
    }
}
