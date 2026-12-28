namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static ArrayFixture;

/// <summary><c>array:flatten</c> over inputs large enough to grow its collector (#2585).</summary>
public class ArrayFlattenTests
{
    private const string Members64 = "array:join((1 to 64) ! [., (., 'x')])";

    [Test]
    public async Task Flatten_ManyNestedMembers_KeepsOrderAndCount(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Evaluate($"array:flatten({Members64})");

        await Assert.That(result.Count).IsEqualTo(192);
        await Assert.That(result[0]).IsEqualTo(XdmItem.FromInteger(1));
        await Assert.That(result[1]).IsEqualTo(XdmItem.FromInteger(1));
        await Assert.That(result[2]).IsEqualTo(XdmItem.FromString("x"));
        await Assert.That(result[3]).IsEqualTo(XdmItem.FromInteger(2));
        await Assert.That(result[190]).IsEqualTo(XdmItem.FromInteger(64));
        await Assert.That(result[191]).IsEqualTo(XdmItem.FromString("x"));
    }

    [Test]
    public async Task Flatten_AnEmptyResult_IsTheEmptySequence(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Evaluate("array:flatten([[], [()]])").Count).IsEqualTo(0);
    }

    [Test]
    public async Task Flatten_ManyMembers_AllocatesNoMoreThanTheResultPlusTheCollector(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = TryCompile($"array:flatten({Members64})", XPathVersion.V31, out _)
            ?? throw new InvalidOperationException();
        using var context = new XPathEvaluationContext();
        XdmSequence result = default;

        AllocationAssert.AtMost(32000, () => result = compiled.Evaluate(context), warmups: 50);

        await Assert.That(result.Count).IsEqualTo(192);
    }
}
