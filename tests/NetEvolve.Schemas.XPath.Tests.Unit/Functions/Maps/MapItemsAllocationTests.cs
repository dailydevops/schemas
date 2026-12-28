namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static MapFixture;

/// <summary><c>map:items</c> over maps large enough to grow its collector (#2585).</summary>
public class MapItemsAllocationTests
{
    private const long BudgetBytes = 8000;
    private const string Entries64 = "map:merge((1 to 64) ! map:entry(., (., 'x')))";

    [Test]
    public async Task Items_ManyEntries_KeepsOrderAndCount(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = TryCompile($"map:items({Entries64})", out _, XPathVersion.V40)
            ?? throw new InvalidOperationException();
        using var context = new XPathEvaluationContext();
        var result = compiled.Evaluate(context);

        await Assert.That(result.Count).IsEqualTo(128);
        await Assert.That(result[0]).IsEqualTo(XdmItem.FromInteger(1));
        await Assert.That(result[1]).IsEqualTo(XdmItem.FromString("x"));
        await Assert.That(result[126]).IsEqualTo(XdmItem.FromInteger(64));
        await Assert.That(result[127]).IsEqualTo(XdmItem.FromString("x"));
    }

    [Test]
    public async Task Items_OnlyEmptyValues_IsTheEmptySequence(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = TryCompile("map:items(map { 1: (), 2: () })", out _, XPathVersion.V40)
            ?? throw new InvalidOperationException();
        using var context = new XPathEvaluationContext();

        await Assert.That(compiled.Evaluate(context).Count).IsEqualTo(0);
    }

    [Test]
    public async Task Items_ManyEntries_AllocatesNoMoreThanTheResultPlusTheCollector(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = Evaluate(Entries64);
        // Call the function item itself, so the measurement holds the invocation and not the map construction.
        var items = TryCompile("map:items#1", out _, XPathVersion.V40) ?? throw new InvalidOperationException();
        using var context = new XPathEvaluationContext();
        _ = items.Evaluate(context)[0].TryGetFunction(out var function);
        XdmSequence[] arguments = [map];
        var result = default(XdmSequence);

        AllocationAssert.AtMost(BudgetBytes, () => result = function!.Invoke(context, arguments), warmups: 50);

        await Assert.That(result.Count).IsEqualTo(128);
    }
}
