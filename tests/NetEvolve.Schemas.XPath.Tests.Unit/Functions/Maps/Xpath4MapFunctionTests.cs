namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// The functions of the <c>map</c> namespace that Functions and Operators 4.0 adds (qt4cg/qtspecs commit f0c99407, 2026-12-15):
/// <c>map:items</c>, <c>map:entries</c>, <c>map:empty</c>, <c>map:filter</c>, and <c>map:build</c>. Each is visible in XPath 4.0 only.
/// </summary>
public class Xpath4MapFunctionTests
{
    private const string MapNamespace = "http://www.w3.org/2005/xpath-functions/map";

    private const string Days =
        "map { 1: 'Sunday', 2: 'Monday', 3: 'Tuesday', 4: 'Wednesday', 5: 'Thursday', 6: 'Friday', 7: 'Saturday' }";

    private static bool TryResolve(string local, int arity, XPathVersion version) =>
        FunctionCatalog.Default.Registry.TryResolve(
            XPathStaticContext.Default.ToBuilder().WithVersion(version).Build(),
            new XPathQName(MapNamespace, local),
            arity,
            XPathHostRequirements.None,
            out _
        );

    [Test]
    [Arguments("items", 1, 1)]
    [Arguments("entries", 1, 1)]
    [Arguments("empty", 1, 1)]
    [Arguments("filter", 2, 2)]
    [Arguments("build", 1, 4)]
    public async Task Registry_ResolvesEachArity_InXPath40Only(
        string local,
        int minArity,
        int maxArity,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var arity = 0; arity <= 6; arity++)
        {
            var expected = arity >= minArity && arity <= maxArity;
            await Assert.That(TryResolve(local, arity, XPathVersion.V20)).IsFalse();
            await Assert.That(TryResolve(local, arity, XPathVersion.V30)).IsFalse();
            await Assert.That(TryResolve(local, arity, XPathVersion.V31)).IsFalse();
            await Assert.That(TryResolve(local, arity, XPathVersion.V40)).IsEqualTo(expected);
        }
    }

    [Test]
    [Arguments("map:items(map { 1: 'a' })")]
    [Arguments("map:entries(map { 1: 'a' })")]
    [Arguments("map:empty(map { 1: 'a' })")]
    [Arguments("map:filter(map { 1: 'a' }, function($k, $v) { true() })")]
    [Arguments("map:build((1, 2))")]
    [Arguments("map:build((1, 2), function($i) { $i }, function($i) { $i }, map {})")]
    public async Task Compile_InXPath31_ReturnsXpst0017_AndInXPath40Succeeds(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    // map:items
    [Arguments("map:items(map { 1: 'yes', 2: 'no' })", "yes|no")]
    [Arguments("map:items(map { 1: ('red', 'green'), 2: ('blue', 'yellow'), 3: () })", "red|green|blue|yellow")]
    [Arguments("map:items(map {})", "")]
    [Arguments("map:items(map:put(map:put(map {}, 'z', 1), 'a', 2))", "1|2")]
    [Arguments("count(map:items(map { 1: (1, 2, 3) }))", "3")]
    [Arguments("map:items(map { 1: map { 'k': 'v' } }) ! map:get(., 'k')", "v")]
    // map:entries
    [Arguments("map:entries(map { 1: 'yes', 0: 'no' }) ! map:keys(.)", "1|0")]
    [Arguments("map:entries(map { 1: 'yes', 0: 'no' }) ! map:get(., 1)", "yes")]
    [Arguments("count(map:entries(map {}))", "0")]
    [Arguments("map:entries(map { 'a': 1, 'b': 2 }) ! map:size(.)", "1|1")]
    [Arguments("map:entries(map { 'a': (1, 2), 'b': () }) ! count(map:get(., map:keys(.)))", "2|0")]
    [Arguments("map:entries(map { 'a': 1 }) ! (. instance of map(*))", "true")]
    // map:empty
    [Arguments("map:empty(map {})", "true")]
    [Arguments("map:empty(map { 1: () })", "false")]
    [Arguments("map:empty(map:remove(map { 1: 'a' }, 1))", "true")]
    // map:filter, the examples of the draft
    [Arguments("map:keys(map:filter(" + Days + ", fn($k, $v) { $k = (1, 7) }))", "1|7")]
    [Arguments("map:items(map:filter(" + Days + ", fn($k, $v) { $v = ('Saturday', 'Sunday') }))", "Sunday|Saturday")]
    // map:filter, the position argument, shorter callbacks, and the empty result as false
    [Arguments("map:keys(map:filter(map { 'a': 1, 'b': 2, 'c': 3 }, fn($k, $v, $pos) { $pos mod 2 = 1 }))", "a|c")]
    [Arguments("map:keys(map:filter(map { 'a': 1, 'b': 2, 'c': 3 }, fn($k, $v) { $v > 1 }))", "b|c")]
    [Arguments("map:keys(map:filter(map { 'a': 1, 'b': 2 }, fn($k) { $k = 'a' }))", "a")]
    [Arguments("map:keys(map:filter(map { 'a': 1, 'b': 2 }, fn() { true() }))", "a|b")]
    [Arguments("map:keys(map:filter(map { 'a': 1, 'b': 2 }, fn($k, $v) { () }))", "")]
    [Arguments("map:keys(map:filter(map { 'a': 1, 'b': 2 }, fn($k, $v) { ($v = 2)[. = true()] }))", "b")]
    [Arguments("map:size(map:filter(map {}, fn($k, $v) { true() }))", "0")]
    [Arguments("count(map:get(map:filter(map { 1: (1, 2, 3) }, fn($k, $v) { count($v) = 3 }), 1))", "3")]
    [Arguments("map:filter(map { 1: 'a', 2: 'b' }, fn($k, $v) { true() }) instance of map(*)", "true")]
    // map:filter keeps the entry order of the source
    [Arguments(
        "map:keys(map:filter(map:put(map:put(map:put(map {}, 'z', 1), 'a', 2), 'm', 3), fn($k, $v) { true() }))",
        "z|a|m"
    )]
    // map:build, the examples of the draft
    [Arguments("map:size(map:build((), string#1))", "0")]
    [Arguments("map:keys(map:build(1 to 10, fn { . mod 3 }))", "1|2|0")]
    [Arguments("map:get(map:build(1 to 10, fn { . mod 3 }), 0)", "3|6|9")]
    [Arguments("map:get(map:build(1 to 10, fn { . mod 3 }), 1)", "1|4|7|10")]
    [Arguments("map:get(map:build(1 to 10, fn { . mod 3 }), 2)", "2|5|8")]
    [Arguments("map:items(map:build(1 to 5, value := format-integer(?, 'w')))", "one|two|three|four|five")]
    [Arguments("map:keys(map:build(1 to 5, value := format-integer(?, 'w')))", "1|2|3|4|5")]
    [Arguments(
        "map:keys(map:build(('January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'), substring(?, 1, 1)))",
        "J|F|M|A|S|O|N|D"
    )]
    [Arguments(
        "map:get(map:build(('January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'), substring(?, 1, 1)), 'J')",
        "January|June|July"
    )]
    [Arguments(
        "map:get(map:build(('January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'), substring(?, 1, 1)), 'M')",
        "March|May"
    )]
    [Arguments("map:keys(map:build(1 to 5, map { 1: ('eins', 'one'), 4: ('vier', 'four') }))", "eins|one|vier|four")]
    [Arguments("map:get(map:build(1 to 5, map { 1: ('eins', 'one'), 4: ('vier', 'four') }), 'four')", "4")]
    [Arguments(
        "map:items(map:build(('apple', 'apricot', 'banana', 'blueberry', 'cherry'), substring(?, 1, 1), string-length#1, map { 'duplicates': fn($a, $b) { $a + $b } }))",
        "12|15|6"
    )]
    [Arguments(
        "map:keys(map:build(('Wang', 'Liu', 'Zhao'), key := fn($name, $pos) { $name }, value := fn($name, $pos) { $pos }))",
        "Wang|Liu|Zhao"
    )]
    [Arguments(
        "map:items(map:build(('Wang', 'Liu', 'Zhao'), key := fn($name, $pos) { $name }, value := fn($name, $pos) { $pos }))",
        "1|2|3"
    )]
    [Arguments(
        "map:keys(map:build(parse-xml('<r><e k=\"x\">1</e><e k=\"y\">2</e><e>3</e></r>')//e, fn { @k })) ! string(.)",
        "x|y"
    )]
    [Arguments("map:build(parse-xml('<r><e k=\"x\">1</e><e k=\"y\">2</e></r>')//e, fn { @k })?x ! string(.)", "1")]
    // map:build, the defaults and the empty sequence for an argument
    [Arguments("map:size(map:build((1, 2, 2), (), (), ()))", "2")]
    [Arguments("map:size(map:build((1, 2, 2)))", "2")]
    [Arguments("map:get(map:build((1, 2, 2)), 2)", "2|2")]
    [Arguments("map:size(map:build((1, 2), options := map { QName('urn:example', 'option'): 1 }))", "2")]
    [Arguments("map:size(map:build((1, 2), options := map {}))", "2")]
    // map:build, the duplicates option
    [Arguments("map:get(map:build(('a', 'b', 'a'), (), fn($i, $p) { $p }), 'a')", "1|3")]
    [Arguments(
        "map:get(map:build(('a', 'b', 'a'), (), fn($i, $p) { $p }, map { 'duplicates': 'combine' }), 'a')",
        "1|3"
    )]
    [Arguments(
        "map:get(map:build(('a', 'b', 'a'), (), fn($i, $p) { $p }, map { 'duplicates': 'use-first' }), 'a')",
        "1"
    )]
    [Arguments(
        "map:get(map:build(('a', 'b', 'a'), (), fn($i, $p) { $p }, map { 'duplicates': 'use-last' }), 'a')",
        "3"
    )]
    [Arguments(
        "count(map:get(map:build(('a', 'b', 'a'), (), fn($i, $p) { $p }, map { 'duplicates': 'use-any' }), 'a'))",
        "1"
    )]
    [Arguments(
        "map:get(map:build(('a', 'b', 'a'), (), fn($i, $p) { $p }, map { 'duplicates': fn($x, $y) { $x * 10 + $y } }), 'a')",
        "13"
    )]
    [Arguments("map:keys(map:build(('a', 'b', 'a'), (), fn($i, $p) { $p }, map { 'duplicates': 'use-last' }))", "a|b")]
    [Arguments(
        "map:get(map:build((1, 1, 1), (), fn($i, $p) { $p }, map { 'duplicates': fn($x, $y) { $x + $y } }), 1)",
        "6"
    )]
    [Arguments(
        "map:get(map:build(('a', 'b', 'a'), (), fn($i, $p) { $p }, map { 'duplicates': fn($x) { $x } }), 'a')",
        "1"
    )]
    [Arguments(
        "map:get(map:build(('a', 'b', 'a'), (), fn($i, $p) { $p }, map { 'duplicates': xs:untypedAtomic('use-last') }), 'a')",
        "3"
    )]
    [Arguments(
        "map:get(map:build(('a', 'b', 'a'), (), fn($i, $p) { $p }, map { 'duplicates': xs:anyURI('use-last') }), 'a')",
        "3"
    )]
    [Arguments(
        "map:get(map:build(('a', 'b', 'a'), (), fn($i, $p) { $p }, map { xs:untypedAtomic('duplicates'): 'use-last' }), 'a')",
        "3"
    )]
    public async Task Functions_FollowTheSpecificationExamples(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = MapFixture.TryCompile(query, out var diagnostic, XPathVersion.V40)
            ?? throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();

        await Assert.That(Delta3Harness.Show(compiled.Evaluate(context))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("map:items(1)", "XPTY0004")]
    [Arguments("map:items(())", "XPTY0004")]
    [Arguments("map:items([ 1 ])", "XPTY0004")]
    [Arguments("map:items((map {}, map {}))", "XPTY0004")]
    [Arguments("map:entries('a')", "XPTY0004")]
    [Arguments("map:empty(1)", "XPTY0004")]
    [Arguments("map:empty(())", "XPTY0004")]
    [Arguments("map:filter(1, fn($k, $v) { true() })", "XPTY0004")]
    [Arguments("map:filter(map { 1: 1 }, 1)", "XPTY0004")]
    [Arguments("map:filter(map { 1: 1 }, ())", "XPTY0004")]
    [Arguments("map:filter(map { 1: 1 }, fn($k, $v, $pos, $x) { true() })", "XPTY0004")]
    [Arguments("map:filter(map { 1: 1 }, fn($k, $v) { 'yes' })", "XPTY0004")]
    [Arguments("map:filter(map { 1: 1 }, fn($k, $v) { (true(), false()) })", "XPTY0004")]
    [Arguments("map:build((1, 2), 5)", "XPTY0004")]
    [Arguments("map:build((1, 2), (), 5)", "XPTY0004")]
    [Arguments("map:build((1, 2), (), (), 5)", "XPTY0004")]
    [Arguments("map:build((1, 2), fn($a, $b, $c) { $a })", "XPTY0004")]
    [Arguments("map:build((1, 2), fn { map {} })", "FOTY0013")]
    [Arguments("map:build(('a', 'a'), (), (), map { 'duplicates': 'reject' })", "FOJS0003")]
    [Arguments("map:build((1, 1.0, 1e0), (), (), map { 'duplicates': 'reject' })", "FOJS0003")]
    [Arguments("map:build(('a', 'b'), (), (), map { 'duplicates': 'reject' })", "")]
    [Arguments("map:build(('a', 'a'), (), (), map { 'duplicates': 'sometimes' })", "FOJS0005")]
    [Arguments("map:build((1, 2), (), (), map { 'duplicates': 42 })", "XPTY0004")]
    [Arguments("map:build((1, 2), (), (), map { 'duplicates': fn($a, $b, $c) { $a } })", "XPTY0004")]
    [Arguments("map:build((1, 2), (), (), map { 'unknown': 1 })", "XPTY0004")]
    [Arguments("map:build((1, 2), (), (), map { QName('', 'option'): 1 })", "XPTY0004")]
    [Arguments("map:build((1, 2), (), (), map { 'duplicates': ('reject', 'combine') })", "XPTY0004")]
    [Arguments("map:filter(map { 1: 1 })", "XPST0017")]
    [Arguments("map:build()", "XPST0017")]
    [Arguments("map:build((1), (), (), (), ())", "XPST0017")]
    [Arguments("map:items()", "XPST0017")]
    [Arguments("map:build((1, 2), unknown := 1)", "XPST0017")]
    [Arguments("map:build((1, 2), (), key := fn { . })", "XPST0017")]
    public async Task Functions_RaiseTheErrorsOfTheDraft(string query, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo(code);
    }

    [Test]
    public async Task Build_RaisesTheErrorOfTheCallbacks_AndCallsNoneForAnEmptyInput(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(MapFixture.Code("map:build((), fn { error() }, fn { error() })", XPathVersion.V40))
            .IsEqualTo(string.Empty);
        await Assert.That(MapFixture.Code("map:build(1, fn { error() })", XPathVersion.V40)).IsEqualTo("FOER0000");
        await Assert.That(MapFixture.Code("map:build(1, (), fn { error() })", XPathVersion.V40)).IsEqualTo("FOER0000");
    }

    [Test]
    public async Task EntriesAndItems_OfALargeMap_KeepTheInsertionOrder(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string source = "map:build(reverse(1 to 500), (), fn { . * 2 })";
        var compiled = MapFixture.TryCompile(
            $"string-join(map:items({source}) ! string(.), ',') eq string-join(map:entries({source}) ! map:items(.) ! string(.), ',')",
            out var diagnostic,
            XPathVersion.V40
        ) ?? throw new InvalidOperationException($"does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();

        await Assert.That(Delta3Harness.Show(compiled.Evaluate(context))).IsEqualTo("true");
        compiled = MapFixture.TryCompile($"map:keys({source})[1] eq 500", out diagnostic, XPathVersion.V40)
            ?? throw new InvalidOperationException($"does not compile: {diagnostic.Code}");

        await Assert.That(Delta3Harness.Show(compiled.Evaluate(context))).IsEqualTo("true");
    }
}
