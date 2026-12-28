namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static MapFixture;

/// <summary>
/// Functions that collect an unknown number of items and return them as one sequence: the collector must not leave a grown
/// <c>List&lt;T&gt;</c> and a second array behind (#2585). Synthetic data only.
/// </summary>
public class CollectedSequenceAllocationTests
{
    private const string Entries64 = "map:merge((1 to 64) ! map:entry(., (., 'x')))";

    // Resolves a function item and measures one invocation, so the measurement holds the call and not the compilation.
    private static XdmSequence Measure(string function, long budget, params XdmSequence[] arguments) =>
        Measure(function, XPathVersion.V40, budget, arguments);

    private static XdmSequence Measure(
        string function,
        XPathVersion version,
        long budget,
        params XdmSequence[] arguments
    )
    {
        var reference = TryCompile(function, out _, version) ?? throw new InvalidOperationException();
        using var context = new XPathEvaluationContext();
        _ = reference.Evaluate(context)[0].TryGetFunction(out var item);
        var result = default(XdmSequence);

        AllocationAssert.AtMost(budget, () => result = item!.Invoke(context, arguments), warmups: 50);

        return result;
    }

    private static XdmSequence Text(char c, int length) =>
        XdmSequence.Create(XdmItem.FromString(new string(c, length)));

    [Test]
    public async Task Characters_ManyCharacters_KeepsOrderAndCount(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Measure("fn:characters#1", long.MaxValue, Text('a', 256));

        await Assert.That(result.Count).IsEqualTo(256);
        await Assert.That(result[255]).IsEqualTo(XdmItem.FromString("a"));
    }

    [Test]
    public async Task Characters_ManyCharacters_AllocatesNoMoreThanTheStringsPlusTheResult(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Measure("fn:characters#1", 15000, Text('a', 256));

        await Assert.That(result.Count).IsEqualTo(256);
    }

    [Test]
    public async Task Graphemes_ManyClusters_AllocatesNoMoreThanTheStringsPlusTheResult(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Measure("fn:graphemes#1", 15000, Text('a', 256));

        await Assert.That(result.Count).IsEqualTo(256);
        await Assert.That(result[0]).IsEqualTo(XdmItem.FromString("a"));
    }

    [Test]
    public async Task IndexOfSubstring_ManyMatches_KeepsOrderAndAllocatesNoMoreThanTheResult(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Measure("fn:index-of-substring#2", 12000, Text('a', 256), Text('a', 1));

        await Assert.That(result.Count).IsEqualTo(256);
        await Assert.That(result[0]).IsEqualTo(XdmItem.FromInteger(1));
        await Assert.That(result[255]).IsEqualTo(XdmItem.FromInteger(256));
    }

    [Test]
    public async Task MapForEach_ManyEntries_KeepsOrderAndAllocatesNoMoreThanTheResultPlusTheCollector(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = Evaluate(Entries64);
        var action = Evaluate("function($k, $v) { $k, $v }");

        var result = Measure("map:for-each#2", XPathVersion.V31, 47000, map, action);

        await Assert.That(result.Count).IsEqualTo(192);
        await Assert.That(result[0]).IsEqualTo(XdmItem.FromInteger(1));
        await Assert.That(result[191]).IsEqualTo(XdmItem.FromString("x"));
    }

    [Test]
    public async Task MapForEachWithPosition_ManyEntries_KeepsOrderAndAllocatesNoMoreThanTheResultPlusTheCollector(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = Evaluate(Entries64);
        var action = Evaluate("function($k, $v, $p) { $k, $p }");

        var result = Measure("map:for-each#2", 40500, map, action);

        await Assert.That(result.Count).IsEqualTo(128);
        await Assert.That(result[127]).IsEqualTo(XdmItem.FromInteger(64));
    }
}
