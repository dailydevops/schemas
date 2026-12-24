namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>
/// A partial application of a V40 higher-order function accepts a callback with fewer parameters than the declared callback type,
/// as a direct call does, and still rejects one with more parameters.
/// </summary>
public class PartialApplicationCallbackTests
{
    [Test]
    [Arguments("map:for-each(?, fn($k, $v) { $v })({ 'a': 1, 'b': 2 })", "2")]
    [Arguments("map:for-each(?, fn($k) { $k })({ 'a': 1 })", "a")]
    [Arguments("map:for-each(?, fn($k, $v, $p) { $p })({ 'a': 1 })", "1")]
    [Arguments("map:filter(?, fn($k, $v) { $v gt 1 })({ 'a': 1, 'b': 2 }) => map:size()", "1")]
    [Arguments("for-each(?, fn($x) { $x + 1 })(1 to 3) => count()", "3")]
    [Arguments("filter(?, fn($x) { $x gt 1 })(1 to 3) => count()", "2")]
    [Arguments("fold-left(?, 0, fn($a, $x) { $a + $x })(1 to 3)", "6")]
    [Arguments("fold-right(?, 0, fn($x, $a) { $a + $x })(1 to 3)", "6")]
    [Arguments("for-each-pair(?, 1 to 2, fn($x, $y) { $x + $y })(1 to 2) => count()", "2")]
    [Arguments("array:for-each(?, fn($x) { $x + 1 })([1, 2]) => array:size()", "2")]
    [Arguments("array:filter(?, fn($x) { $x gt 1 })([1, 2]) => array:size()", "1")]
    [Arguments("array:fold-left(?, 0, fn($a, $x) { $a + $x })([1, 2])", "3")]
    [Arguments("array:fold-right(?, 0, fn($x, $a) { $a + $x })([1, 2])", "3")]
    [Arguments("array:for-each-pair(?, [1, 2], fn($x, $y) { $x + $y })([1, 2]) => array:size()", "2")]
    public async Task PartialApplication_AcceptsACallbackWithFewerParameters_InXPath40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(expression);

        await Assert.That(Run(expression)).EndsWith(":" + expected);
    }

    [Test]
    [Arguments("map:for-each(?, fn($k, $v, $p, $q) { $v })")]
    [Arguments("for-each(?, fn($x, $p, $q) { $x })")]
    [Arguments("array:fold-left(?, 0, fn($a, $x, $p, $q) { $a })")]
    public async Task PartialApplication_RejectsACallbackWithMoreParameters_InXPath40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(expression);

        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");
    }
}
