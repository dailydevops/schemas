namespace NetEvolve.Schemas.XPath.Tests.Unit.Api;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>A host function that returns an error without a diagnostic still raises an identifiable error.</summary>
public class HostFunctionErrorTests
{
    [Test]
    public async Task HostFunction_ReturningErrorWithoutDiagnostic_RaisesFOER0000OfKindFunction(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var name = new XPathQName(ApiFixture.FunctionNamespace, "silent-failure");
        var statics = ApiFixture
            .Builder()
            .WithLibrary(new XPathFunctionLibrary("host", [new SilentFailingFunction(name)]))
            .Build();
        var expression = XPathExpression.Compile("fn:silent-failure()", statics);
        using var context = new XPathEvaluationContext();

        var outcome = expression.TryEvaluate(context);

        await Assert.That(outcome.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(outcome.Diagnostic.Code).IsEqualTo("FOER0000");
        await Assert.That(outcome.Diagnostic.Kind).IsEqualTo(XPathErrorKind.Function);
        await Assert.That(outcome.Diagnostic.Message).IsNotEmpty();
    }
}
