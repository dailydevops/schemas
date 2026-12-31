namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// <c>fn:subsequence</c> and <c>fn:slice</c> with positions at and beyond the <c>xs:long</c> range (#3483): a position that the
/// <c>xs:double</c> arithmetic of <c>fn:subsequence</c> cannot keep exact raises FOAR0002 under XPath 4.0 and is unchanged
/// under XPath 3.1; <c>fn:slice</c> reads every position of the <c>xs:long</c> range exactly, so the alignment of a step is kept.
/// </summary>
public class LargePositionTests
{
    [Test]
    [Arguments("subsequence(('a', 'b', 'c'), -9223372036854775805, 9223372036854775807)")]
    [Arguments("subsequence(('a', 'b', 'c'), -18446744073709551615, 18446744073709551617)")]
    [Arguments("subsequence(('a', 'b', 'c'), 1, 9223372036854775808)")]
    public async Task Subsequence_BeyondTheLongRange_UnderXPath40_RaisesFOAR0002(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(query, XPathVersion.V40)).IsEqualTo("FOAR0002");
    }

    [Test]
    [Arguments("subsequence(('a', 'b', 'c'), -9223372036854775805, 9223372036854775807)", "")]
    [Arguments("subsequence(('a', 'b', 'c'), 1, 9223372036854775808)", "a|b|c")]
    public async Task Subsequence_BeyondTheLongRange_UnderXPath31_IsUnchanged(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Show(query, XPathVersion.V31)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("subsequence(('a', 'b', 'c'), 2, 9007199254740991)", "b|c")]
    [Arguments("subsequence(('a', 'b', 'c'), 2, xs:double('INF'))", "b|c")]
    [Arguments("subsequence(('a', 'b', 'c'), xs:double('-INF'), xs:double('INF'))", "")]
    [Arguments("subsequence(('a', 'b', 'c'), -1000000000000, 1000000000003)", "a|b")]
    public async Task Subsequence_WithinTheExactRange_IsUnchangedUnderXPath40(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Show(query, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("slice(('a', 'b', 'c'), 9223372036854775807, -9223372036854775807 - 1, -2)", "c|a")]
    [Arguments("slice(('a', 'b', 'c'), 9223372036854775807, -9223372036854775807, -2)", "c|a")]
    [Arguments("slice(('a', 'b', 'c', 'd'), 9223372036854775806, -9223372036854775807 - 1, -2)", "d|b")]
    [Arguments("slice(('a', 'b', 'c'), -9223372036854775807 - 1, 9223372036854775807, 2)", "b")]
    [Arguments("slice(('a', 'b', 'c'), -9223372036854775807 - 1)", "a|b|c")]
    [Arguments("slice(('a', 'b', 'c'), 2, 3, 9223372036854775807)", "b")]
    [Arguments("slice(('a', 'b', 'c'), 3, 1, -9223372036854775807 - 1)", "c")]
    public async Task Slice_AtTheLimitsOfTheLongRange_KeepsTheAlignmentOfTheStep(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Show(query, XPathVersion.V40)).IsEqualTo(expected);
    }

    private static string Show(string query, XPathVersion version)
    {
        var compiled = ArrayFixture.TryCompile(query, version, out var diagnostic)
            ?? throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled.Evaluate(context));
    }
}
