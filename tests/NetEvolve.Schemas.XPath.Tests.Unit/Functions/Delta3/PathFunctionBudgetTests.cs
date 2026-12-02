namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:path</c> charges the sibling positions it counts to the work budget (#1932).</summary>
public class PathFunctionBudgetTests
{
    [Test]
    public async Task Path_OverAFlatListOfSiblings_ExhaustsASmallWorkBudget(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = Delta3Harness.Call(
            "parse-xml",
            Delta3Harness.Str("<r>" + string.Concat(System.Linq.Enumerable.Repeat("<x/>", 2_000)) + "</r>")
        );
        _ = document[0].TryGetNode(out var root);
        var last = Delta3Harness.Child(Delta3Harness.Child(root, 0), 1_999);
        _ = Delta3Harness.TryResolve("path", 1, out var function, XPathVersion.V31);
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(500) };

        var exception = await Assert
            .That(() => function!.Call(context, [Delta3Harness.Nodes(last)]))
            .Throws<XPathException>();

        await Assert.That(exception!.Diagnostic.QName).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded);
    }

    [Test]
    public async Task Path_WithinTheBudget_StillReturnsThePath(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = Delta3Harness.Call(
            "parse-xml",
            Delta3Harness.Str("<r>" + string.Concat(System.Linq.Enumerable.Repeat("<x/>", 20)) + "</r>")
        );
        _ = document[0].TryGetNode(out var root);
        var last = Delta3Harness.Child(Delta3Harness.Child(root, 0), 19);
        _ = Delta3Harness.TryResolve("path", 1, out var function, XPathVersion.V31);
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(500) };

        var result = function!.Call(context, [Delta3Harness.Nodes(last)]);

        await Assert.That(Delta3Harness.Show(result)).IsEqualTo("/Q{}r[1]/Q{}x[20]");
    }
}
