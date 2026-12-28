namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// <c>fn:deep-equal</c> under XPath 4.0 compares function items that are neither maps nor arrays by recognizable equivalence and
/// never raises FOTY0015 for them (F&amp;O 4.0, fn:deep-equal; Data Model 4.0, Function equivalence; #3152).
/// </summary>
public class DeepEqualFunctionItemTests
{
    [Test]
    [Arguments("deep-equal(count#1, count#1)", "boolean:True")]
    [Arguments("deep-equal(fn{.+1}, fn{.+1})", "boolean:True")]
    [Arguments("deep-equal(function{.+1}, function{.+1})", "boolean:True")]
    [Arguments("deep-equal(fn { . + 1 }, fn{.+1})", "boolean:True")]
    [Arguments("deep-equal(contains(?, 'e'), contains(?, 'e'))", "boolean:True")]
    [Arguments("deep-equal(substring(?, 6), substring(?, 3 * 2))", "boolean:True")]
    [Arguments("let $x := count#1 return deep-equal($x, count#1)", "boolean:True")]
    [Arguments("let $x := fn{.+1} return deep-equal($x, $x)", "boolean:True")]
    [Arguments("deep-equal(position#0, position#0)", "boolean:True")]
    [Arguments("deep-equal(function($a) { $a + 1 }, function($a) { $a + 1 })", "boolean:True")]
    [Arguments("deep-equal([fn{.+1}], [fn{.+1}])", "boolean:True")]
    [Arguments("deep-equal((fn{.+1}, 1), (fn{.+1}, 1))", "boolean:True")]
    [Arguments("deep-equal(max#1, min#1)", "boolean:False")]
    [Arguments("deep-equal(fn{.+1}, fn{.+2})", "boolean:False")]
    [Arguments("deep-equal(fn{'a b'}, fn{'a  b'})", "boolean:False")]
    [Arguments("deep-equal(contains(?, 'e'), contains(?, 'E'))", "boolean:False")]
    [Arguments("deep-equal(23 -> string#0, 24 -> string#0)", "boolean:False")]
    [Arguments("deep-equal(let $n := 1 return fn{$n + 1}, let $n := 2 return fn{$n + 1})", "boolean:False")]
    [Arguments("deep-equal(let $n := 1 return fn{$n + 1}, let $n := 1 return fn{$n + 1})", "boolean:True")]
    [Arguments("deep-equal(let $n := 1 return fn{$n + 1}, let $n := 1.0 return fn{$n + 1})", "boolean:False")]
    [Arguments("deep-equal(fn{.+1}, count#1)", "boolean:False")]
    [Arguments("deep-equal(fn{.+1}, 1)", "boolean:False")]
    [Arguments("deep-equal(1, fn{.+1})", "boolean:False")]
    [Arguments("deep-equal(fn{.+1}, [1])", "boolean:False")]
    [Arguments("deep-equal([1], fn{.+1})", "boolean:False")]
    [Arguments("deep-equal(fn{.+1}, map { 'a': 1 })", "boolean:False")]
    [Arguments("deep-equal(map { 'a': 1 }, fn{.+1})", "boolean:False")]
    [Arguments("deep-equal(abs#1, 1)", "boolean:False")]
    [Arguments("deep-equal(1, abs#1)", "boolean:False")]
    [Arguments("deep-equal([fn{.+1}], [fn{.+2}])", "boolean:False")]
    public async Task DeepEqual_OnFunctionItemsUnderXPath40_ComparesRecognizableEquivalence(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("deep-equal(function($a) { $a + 1 }, function($a) { $a + 1 })")]
    [Arguments("deep-equal(abs#1, abs#1)")]
    public async Task DeepEqual_OnFunctionItemsUnderXPath31_StillRaisesFOTY0015(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V31)).IsEqualTo("FOTY0015");
    }
}
