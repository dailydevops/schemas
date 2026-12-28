namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Core;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps.MapFixture;

/// <summary>The constructor functions of the built-in list types over many tokens (#2585).</summary>
public class ListConstructorAllocationTests
{
    private const int Tokens = 256;
    private const long BudgetBytes = 19000;

    private static readonly string Text = string.Join(' ', Enumerable.Range(0, Tokens).Select(i => "t" + i));

    private static XdmFunction Constructor(string name, XPathEvaluationContext context)
    {
        var reference = TryCompile($"{name}#1", out _) ?? throw new InvalidOperationException();
        _ = reference.Evaluate(context)[0].TryGetFunction(out var function);
        return function!;
    }

    [Test]
    public async Task Construct_ManyTokens_KeepsOrderAndCount(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var result = Constructor("xs:NMTOKENS", context)
            .Invoke(context, [XdmSequence.Create(XdmItem.FromString(Text))]);

        await Assert.That(result.Count).IsEqualTo(Tokens);
        _ = result[0].TryGetString(out var first);
        _ = result[Tokens - 1].TryGetString(out var last);
        await Assert.That(first).IsEqualTo("t0");
        await Assert.That(last).IsEqualTo("t" + (Tokens - 1));
    }

    [Test]
    public async Task Construct_OneToken_IsOneItem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var result = Constructor("xs:IDREFS", context).Invoke(context, [XdmSequence.Create(XdmItem.FromString(" a "))]);

        await Assert.That(result.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Construct_ManyTokens_AllocatesNoMoreThanTheTokensAndTheResult(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var function = Constructor("xs:NMTOKENS", context);
        XdmSequence[] arguments = [XdmSequence.Create(XdmItem.FromString(Text))];
        var result = default(XdmSequence);

        AllocationAssert.AtMost(BudgetBytes, () => result = function.Invoke(context, arguments), warmups: 50);

        await Assert.That(result.Count).IsEqualTo(Tokens);
    }
}
