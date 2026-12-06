namespace NetEvolve.Schemas.XPath.Tests.Unit.Api;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;

/// <summary>A host function may declare its static result type; one that declares none keeps <c>item()*</c> (#2378).</summary>
public class HostFunctionResultTypeTests
{
    private const XPathHostRequirements AllHostSlots = (XPathHostRequirements)(-1);

    private static SequenceTypeInfo ResultOf(XPathHostFunction host)
    {
        var statics = XPathStaticContext.Default.ToBuilder().WithFunction(host).Build();
        _ = FunctionCatalog.Default.Registry.TryResolve(statics, host.Name, 0, AllHostSlots, out var function);
        return NamedFunction.SignatureOf(function!, 0).Result;
    }

    private static bool Equivalent(SequenceTypeInfo a, SequenceTypeInfo b) => a.IsSubtypeOf(b) && b.IsSubtypeOf(a);

    [Test]
    public async Task DeclaredResultType_Default_IsNull(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(new ResultHost(null).DeclaredResultType).IsNull();
    }

    [Test]
    public async Task Signature_NoDeclaration_ReportsItemStar(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ReferenceEquals(ResultOf(new ResultHost(null)), SequenceTypeInfo.AnyItems)).IsTrue();
    }

    [Test]
    public async Task Signature_DeclaredResult_ReportsTheDeclaredType(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var host = new ResultHost(new XPathHostResultType(XPathHostItemType.String, XPathHostOccurrence.ZeroOrOne));

        await Assert.That(Equivalent(ResultOf(host), DeclaredResultTypes.Bind("xs:string?"))).IsTrue();
    }

    [Test]
    public async Task ResultType_ConstructedWithValues_ExposesThem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = new XPathHostResultType(XPathHostItemType.Integer, XPathHostOccurrence.OneOrMore);

        await Assert.That(result.ItemType).IsEqualTo(XPathHostItemType.Integer);
        await Assert.That(result.Occurrence).IsEqualTo(XPathHostOccurrence.OneOrMore);
    }

    [Test]
    [Arguments(-1, 0)]
    [Arguments(18, 0)]
    [Arguments(0, -1)]
    [Arguments(0, 4)]
    public async Task ResultType_UndefinedEnumValue_ThrowsArgumentOutOfRangeException(
        int itemType,
        int occurrence,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
        {
            _ = new XPathHostResultType((XPathHostItemType)itemType, (XPathHostOccurrence)occurrence);
            return Task.CompletedTask;
        });
    }

    private sealed class ResultHost(XPathHostResultType? result)
        : XPathHostFunction(new XPathQName("urn:test", "result"), 0, 0)
    {
        public override XPathHostResultType? DeclaredResultType => result;

        public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation) => XPathEvaluationStatus.Ok;
    }
}
