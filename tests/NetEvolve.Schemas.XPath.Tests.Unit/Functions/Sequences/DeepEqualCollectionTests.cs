namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary><c>fn:deep-equal</c> compares arrays member-wise and maps entry-wise, and rejects other function items (F&amp;O 3.1, 14.3.1; #1865).</summary>
public class DeepEqualCollectionTests
{
    [Test]
    [Arguments("deep-equal([1, 2], [1, 2])", "boolean:True")]
    [Arguments("deep-equal([1, 2], [1, 3])", "boolean:False")]
    [Arguments("deep-equal([1, 2], [1, 2, 3])", "boolean:False")]
    [Arguments("deep-equal([1, (2, 3)], [1, (2, 3)])", "boolean:True")]
    [Arguments("deep-equal([1, (2, 3)], [1, 2, 3])", "boolean:False")]
    [Arguments("deep-equal([[1], [2]], [[1], [2]])", "boolean:True")]
    [Arguments("deep-equal([], [])", "boolean:True")]
    [Arguments("deep-equal([1], 1)", "boolean:False")]
    [Arguments("deep-equal(1, [1])", "boolean:False")]
    [Arguments("deep-equal(([1], 2), ([1], 2))", "boolean:True")]
    [Arguments("deep-equal(map { 'a': 1 }, map { 'a': 1 })", "boolean:True")]
    [Arguments("deep-equal(map { 'a': 1 }, map { 'a': 2 })", "boolean:False")]
    [Arguments("deep-equal(map { 'a': 1 }, map { 'b': 1 })", "boolean:False")]
    [Arguments("deep-equal(map { 'a': 1 }, map { 'a': 1, 'b': 2 })", "boolean:False")]
    [Arguments("deep-equal(map { 'a': 1, 'b': 2 }, map { 'b': 2, 'a': 1 })", "boolean:True")]
    [Arguments("deep-equal(map { 'a': [1, map { 'b': 2 }] }, map { 'a': [1, map { 'b': 2 }] })", "boolean:True")]
    [Arguments("deep-equal(map {}, map {})", "boolean:True")]
    [Arguments("deep-equal(map { 1: 'x' }, map { 1.0: 'x' })", "boolean:True")]
    [Arguments("deep-equal(map { 'a': 1 }, [1])", "boolean:False")]
    [Arguments("deep-equal(map { 'a': 1 }, 'a')", "boolean:False")]
    [Arguments("deep-equal([1], map { 'a': 1 })", "boolean:False")]
    [Arguments("deep-equal('a', map { 'a': 1 })", "boolean:False")]
    [Arguments("deep-equal('a', [1])", "boolean:False")]
    [Arguments(
        "deep-equal(map { 'a': 1 }, map { 'a': 1 }, 'http://www.w3.org/2005/xpath-functions/collation/codepoint')",
        "boolean:True"
    )]
    [Arguments("deep-equal(map { 'a': (1, 2) }, map { 'a': (1, 3) })", "boolean:False")]
    public async Task DeepEqual_OnArraysAndMaps_ComparesTheirContent(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("deep-equal(abs#1, abs#1)")]
    [Arguments("deep-equal(abs#1, 1)")]
    [Arguments("deep-equal(1, abs#1)")]
    [Arguments("deep-equal([1], abs#1)")]
    [Arguments("deep-equal(map { 'a': 1 }, abs#1)")]
    [Arguments("deep-equal(abs#1, [1])")]
    [Arguments("deep-equal(abs#1, map { 'a': 1 })")]
    [Arguments("deep-equal([abs#1], [abs#1])")]
    [Arguments("deep-equal(map { 'a': abs#1 }, map { 'a': abs#1 })")]
    public async Task DeepEqual_OnOtherFunctionItems_RaisesFOTY0015(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression)).IsEqualTo("FOTY0015");
    }

    [Test]
    public async Task DeepEqual_OnArraysNestedBeyondTheLimit_RaisesTheDepthError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string nested = "array:fold-left(array:join((1 to 60) ! [.]), [], function($a, $m) { [$a] })";

        await Assert.That(DepthCode($"deep-equal({nested}, {nested})")).IsEqualTo("XP0003");
    }

    private static string DepthCode(string expression)
    {
        var compiled = MapFixture.TryCompile(expression, out var diagnostic);
        if (compiled is null)
        {
            return diagnostic.QName.LocalName;
        }

        using var context = new NetEvolve.Schemas.XPath.Context.XPathEvaluationContext
        {
            Limits = NetEvolve.Schemas.XPath.Limits.XPathLimits.Default.WithMaxRecursionDepth(20),
        };
        try
        {
            _ = compiled.Evaluate(context);
            return string.Empty;
        }
        catch (NetEvolve.Schemas.XPath.Errors.XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }
}
