namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>
/// The changed signatures of existing functions in Functions and Operators 4.0 (qt4cg/qtspecs commit f0c99407, 2026-12-15): a V40 overload
/// next to the unchanged V31 one. Each case runs under XPath 4.0 and states what XPath 3.1 does with the same call.
/// </summary>
public class Xpath4ChangedSignatureTests
{
    // A call that XPath 3.1 rejects with a type error (or FOAP0001) and XPath 4.0 accepts.
    [Test]
    [Arguments("for-each(('a', 'b'), function($i, $p) { $p })", "integer:1, integer:2", "XPTY0004")]
    [Arguments(
        "for-each(('one', 'two'), function($item, $pos) { $pos || '. ' || $item })",
        "string:1. one, string:2. two",
        "XPTY0004"
    )]
    [Arguments(
        "filter((1, 1, 2, 3, 4, 4, 5), function($item, $pos) { $pos > 3 }) ! string()",
        "string:3, string:4, string:4, string:5",
        "XPTY0004"
    )]
    [Arguments("filter(1 to 3, function($x) { () })", "()", "XPTY0004")]
    [Arguments(
        "for-each-pair((1, 8, 2), (3, 4, 3), function($a, $b, $p) { $p || ': ' || max(($a, $b)) })",
        "string:1: 3, string:2: 8, string:3: 3",
        "XPTY0004"
    )]
    [Arguments("fold-left(1 to 4, 7, function($acc) { $acc })", "integer:7", "XPTY0004")]
    [Arguments("fold-right(1 to 4, 7, function($item) { $item })", "integer:1", "XPTY0004")]
    [Arguments("sort((3, 1, 2), (), ()) ! string()", "string:1, string:2, string:3", "XPTY0004")]
    [Arguments("sort((2, 1), (), function() { 1 }) ! string()", "string:2, string:1", "XPTY0004")]
    [Arguments("apply(concat#2, ['a', 'b', 'c'])", "string:ab", "FOAP0001")]
    [Arguments("apply(function() { 5 }, [1, 2])", "integer:5", "FOAP0001")]
    public async Task ChangedSignature_IsAcceptedInXPath40_AndRejectedInXPath31(
        string expression,
        string expected,
        string v31Code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
        await Assert.That(Code(expression, XPathVersion.V31)).IsEqualTo(v31Code);
    }

    // The unchanged V31 behavior, asserted under both versions where the 4.0 draft keeps the rule.
    [Test]
    [Arguments("for-each(1 to 3, function($x) { $x * 2 })", "integer:2, integer:4, integer:6")]
    [Arguments("filter(1 to 6, function($x) { $x mod 2 = 0 })", "integer:2, integer:4, integer:6")]
    [Arguments("fold-left(1 to 5, 0, function($a, $b) { $a + $b })", "integer:15")]
    [Arguments("fold-right(1 to 5, '', function($a, $b) { concat($a, $b) })", "string:12345")]
    [Arguments("for-each-pair(1 to 3, 4 to 6, function($a, $b) { $a + $b })", "integer:5, integer:7, integer:9")]
    [Arguments("sort((3, 1, 2), (), function($x) { -$x })", "integer:3, integer:2, integer:1")]
    [Arguments("apply(concat#3, ['a', 'b', 'c'])", "string:abc")]
    public async Task UnchangedBehavior_IsTheSameInXPath31_AndXPath40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathVersion.V31)).IsEqualTo(expected);
        await Assert.That(Run(expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("filter(1 to 3, function($x) { 1 })")]
    [Arguments("filter(1 to 3, function($x) { (true(), false()) })")]
    [Arguments("for-each(1 to 3, function($a, $b, $c) { 1 })")]
    [Arguments("filter(1 to 3, function($a, $b, $c) { true() })")]
    [Arguments("for-each-pair(1, 2, function($a, $b, $c, $d) { 1 })")]
    [Arguments("fold-left(1 to 3, 0, function($a, $b, $c) { 1 })")]
    [Arguments("sort((2, 1), (), function($a, $b) { 1 })")]
    public async Task ChangedSignature_WhenTheCallbackHasTooManyParameters_RaisesXpty0004InXPath40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("apply(concat#3, ['a', 'b'])")]
    public async Task Apply_WhenTheArrayIsSmallerThanTheArity_RaisesFoap0001InBothVersions(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression, XPathVersion.V31)).IsEqualTo("FOAP0001");
        await Assert.That(Code(expression, XPathVersion.V40)).IsEqualTo("FOAP0001");
    }

    // map and array: a callback may take the position as an extra argument; XPath 3.1 rejects it.
    [Test]
    [Arguments(
        "sort(map:for-each(map { 'a': 1, 'b': 2 }, function($k, $v, $p) { $p })) ! string()",
        "string:1, string:2",
        "XPTY0004"
    )]
    [Arguments("count(map:filter(map { 'a': 1, 'b': 2 }, function($k, $v, $p) { $p = 1 }))", "integer:1", "XPST0017")]
    [Arguments("array:for-each(['a', 'b'], function($m, $p) { $p })?* ! string()", "string:1, string:2", "XPTY0004")]
    [Arguments(
        "array:filter(['a', 'b', 'c'], function($m, $p) { $p ne 2 })?* ! string()",
        "string:a, string:c",
        "XPTY0004"
    )]
    [Arguments("count(array:filter(['a', 'b'], function($m) { () })?*)", "integer:0", "XPTY0004")]
    [Arguments(
        "array:for-each-pair(['a', 'b'], ['x', 'y'], function($m, $n, $p) { $m || $n || $p })?* ! string()",
        "string:ax1, string:by2",
        "XPTY0004"
    )]
    [Arguments("array:fold-left([1, 2, 3], 0, function($acc) { $acc })", "integer:0", "XPTY0004")]
    [Arguments("array:fold-right([1, 2, 3], 0, function($member) { $member })", "integer:1", "XPTY0004")]
    [Arguments("array:sort([2, 1], (), ())?* ! string()", "string:1, string:2", "XPTY0004")]
    [Arguments("array:sort([2, 1], (), function() { 1 })?* ! string()", "string:2, string:1", "XPTY0004")]
    public async Task MapAndArrayCallbacks_AcceptTheDraftSignatureInXPath40_AndNotInXPath31(
        string expression,
        string expected,
        string v31Code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
        await Assert.That(Code(expression, XPathVersion.V31)).IsEqualTo(v31Code);
    }

    [Test]
    [Arguments("map:get(map { 'a': 1 }, 'b', 'dflt')", "string:dflt", "XPST0017")]
    [Arguments("map:get(map { 'a': 1 }, 'a', 'dflt')", "integer:1", "XPST0017")]
    [Arguments("array:get(['a'], 3, 'dflt')", "string:dflt", "XPST0017")]
    [Arguments("array:get(['a'], 1, 'dflt')", "string:a", "XPST0017")]
    public async Task DefaultArgument_IsAnXPath40OverloadOnly(
        string expression,
        string expected,
        string v31Code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
        await Assert.That(Code(expression, XPathVersion.V31)).IsEqualTo(v31Code);
    }

    [Test]
    [Arguments("array:get(['a'], 3)")]
    public async Task ArrayGet_OutOfBounds_StillRaisesFoay0001WithoutADefault(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression, XPathVersion.V31)).IsEqualTo("FOAY0001");
        await Assert.That(Code(expression, XPathVersion.V40)).IsEqualTo("FOAY0001");
    }
}
