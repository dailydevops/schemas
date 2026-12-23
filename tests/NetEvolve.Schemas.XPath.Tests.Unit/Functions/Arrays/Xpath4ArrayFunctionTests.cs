namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The functions of the <c>array</c> namespace that Functions and Operators 4.0 adds (qt4cg/qtspecs commit f0c99407, 2026-12-15):
/// <c>array:empty</c>, <c>array:index-of</c>, <c>array:index-where</c>, <c>array:slice</c>, <c>array:foot</c>, <c>array:trunk</c>,
/// <c>array:build</c>, <c>array:split</c>, <c>array:sort-by</c>, <c>array:sort-with</c>, and <c>array:items</c>. Each is visible in XPath
/// 4.0 only. <c>array:members</c> and <c>array:of-members</c> are defined on JNodes, which the engine does not have, so they stay
/// unregistered; a test pins that.
/// </summary>
public class Xpath4ArrayFunctionTests
{
    private const string ArrayNamespace = "http://www.w3.org/2005/xpath-functions/array";
    private const string Letters = "[ 'a', 'b', 'c', 'd', 'e' ]";
    private const string HtmlCollation = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";

    private static bool TryResolve(string local, int arity, XPathVersion version) =>
        FunctionCatalog.Default.Registry.TryResolve(
            XPathStaticContext.Default.ToBuilder().WithVersion(version).Build(),
            new XPathQName(ArrayNamespace, local),
            arity,
            XPathHostRequirements.None,
            out _
        );

    private static string Run(string query)
    {
        var compiled = MapFixture.TryCompile(query, out var diagnostic, XPathVersion.V40)
            ?? throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled.Evaluate(context));
    }

    [Test]
    [Arguments("empty", 1, 1)]
    [Arguments("index-of", 2, 3)]
    [Arguments("index-where", 2, 2)]
    [Arguments("slice", 1, 4)]
    [Arguments("foot", 1, 1)]
    [Arguments("trunk", 1, 1)]
    [Arguments("build", 1, 2)]
    [Arguments("split", 1, 1)]
    [Arguments("sort-by", 2, 2)]
    [Arguments("sort-with", 2, 2)]
    [Arguments("items", 1, 1)]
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
    [Arguments("array:empty([])")]
    [Arguments("array:index-of([ 1 ], 1)")]
    [Arguments("array:index-of([ 1 ], 1, ())")]
    [Arguments("array:index-where([ 1 ], boolean#1)")]
    [Arguments("array:slice([ 1 ])")]
    [Arguments("array:slice([ 1 ], 1, 1, 1)")]
    [Arguments("array:foot([ 1 ])")]
    [Arguments("array:trunk([ 1 ])")]
    [Arguments("array:build((1, 2))")]
    [Arguments("array:build((1, 2), fn { . })")]
    [Arguments("array:split([ 1 ])")]
    [Arguments("array:sort-by([ 1 ], ())")]
    [Arguments("array:sort-with([ 1 ], compare#2)")]
    [Arguments("array:items([ 1 ])")]
    public async Task Compile_InXPath31_ReturnsXpst0017_AndInXPath40Succeeds(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(MapFixture.Code(query, XPathVersion.V30)).IsEqualTo("XPST0017");
        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("array:members([])")]
    [Arguments("array:of-members(())")]
    public async Task MembersAndOfMembers_NeedJNodes_AndStayUnregistered(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo("XPST0017");
    }

    [Test]
    // array:empty
    [Arguments("array:empty([ 'a', 'b', 'c' ])", "false")]
    [Arguments("array:empty([])", "true")]
    [Arguments("array:empty([ [] ])", "false")]
    [Arguments("array:empty([ () ])", "false")]
    // array:index-of, the examples of the draft
    [Arguments("array:index-of([ 10, 20, 30, 30, 20, 10 ], 20)", "2|5")]
    [Arguments("array:index-of([ (), 1, (5, 6), (6, 7) ], (6, 7))", "4")]
    [Arguments("array:index-of([ 'a', ('b', 'C'), 'd' ], ('B', 'c'), '" + HtmlCollation + "')", "2")]
    [Arguments("array:index-of([ '1', xs:untypedAtomic('1'), 1, current-date() ], '1')", "1|2")]
    [Arguments("array:index-of([], 1)", "")]
    [Arguments("array:index-of([ 1, 2 ], 3)", "")]
    [Arguments("array:index-of([ (), 1 ], ())", "1")]
    [Arguments("array:index-of([ 'a', 'A' ], 'a', ())", "1")]
    [Arguments("array:index-of([ 'a', 'A' ], 'a', '" + HtmlCollation + "')", "1|2")]
    [Arguments("array:index-of([ [ 1 ], [ 2 ], [ 1 ] ], [ 1 ])", "1|3")]
    [Arguments("array:index-of([ map { 'a': 1 }, map { 'a': 2 } ], map { 'a': 2 })", "2")]
    [Arguments("array:index-of([ xs:double('NaN') ], xs:double('NaN'))", "1")]
    // array:index-where, the examples of the draft
    [Arguments("array:index-where([], boolean#1)", "")]
    [Arguments("array:index-where([ 0, (), 4, 9 ], boolean#1)", "3|4")]
    [Arguments("array:index-where(array { 1 to 10 }, fn { . mod 2 = 0 })", "2|4|6|8|10")]
    [Arguments(
        "array:index-where([ 'January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December' ], contains(?, 'r'))",
        "1|2|3|4|9|10|11|12"
    )]
    [Arguments("array:index-where([ (1, 2, 3), (4, 5, 6), (7, 8) ], fn($m) { count($m) = 3 })", "1|2")]
    [Arguments("array:index-where([ 'a', 'b', 'c', 'd' ], fn($m, $pos) { $pos mod 2 = 0 })", "2|4")]
    [Arguments("array:index-where([ 'a', 'b' ], fn($m) { () })", "")]
    [Arguments("array:index-where([ 'a', 'b' ], fn() { true() })", "1|2")]
    // array:slice, the examples of the draft (the input is a b c d e)
    [Arguments("deep-equal(array:slice(" + Letters + ", start := 2, end := 4), [ 'b', 'c', 'd' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", start := 2), [ 'b', 'c', 'd', 'e' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", end := 2), [ 'a', 'b' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", start := 3, end := 3), [ 'c' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", start := 4, end := 3), [ 'd', 'c' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", start := 2, end := 5, step := 2), [ 'b', 'd' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", start := 5, end := 2, step := -2), [ 'e', 'c' ])", "true")]
    [Arguments("array:size(array:slice(" + Letters + ", start := 2, end := 5, step := -2))", "0")]
    [Arguments("array:size(array:slice(" + Letters + ", start := 5, end := 2, step := 2))", "0")]
    [Arguments("deep-equal(array:slice(" + Letters + "), " + Letters + ")", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", start := -1), [ 'e' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", start := -3), [ 'c', 'd', 'e' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", end := -2), [ 'a', 'b', 'c', 'd' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", start := 2, end := -2), [ 'b', 'c', 'd' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", start := -2, end := 2), [ 'd', 'c', 'b' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", start := -4, end := -2), [ 'b', 'c', 'd' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", start := -2, end := -4), [ 'd', 'c', 'b' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", start := -4, end := -2, step := 2), [ 'b', 'd' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", start := -2, end := -4, step := -2), [ 'd', 'b' ])", "true")]
    [Arguments("deep-equal(array:slice([ 'a', 'b', 'c', 'd' ], 0), [ 'a', 'b', 'c', 'd' ])", "true")]
    [Arguments("deep-equal(array:slice([ 'a' ], 2), [ 'a' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", end := 0), " + Letters + ")", "true")]
    // array:slice, positional arguments, empty arguments, members that are sequences, and the empty array
    [Arguments("deep-equal(array:slice(" + Letters + ", 2, 4), [ 'b', 'c', 'd' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", 1, 5, 2), [ 'a', 'c', 'e' ])", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", (), (), ()), " + Letters + ")", "true")]
    [Arguments("deep-equal(array:slice(" + Letters + ", step := -1), [ 'e', 'd', 'c', 'b', 'a' ])", "true")]
    [Arguments("deep-equal(array:slice([ (1, 2), 3, () ], 2), [ 3, () ])", "true")]
    [Arguments("array:size(array:slice([], 1))", "0")]
    [Arguments("array:slice([ 'a', 'b' ], 2) instance of array(*)", "true")]
    // array:foot and array:trunk
    [Arguments("array:foot([ 5, 6, 7, 8 ])", "8")]
    [Arguments("array:size(array:foot([ [ 'a', 'b' ], [ 'c', 'd' ] ]))", "2")]
    [Arguments("array:foot([ ('a', 'b'), ('c', 'd') ])", "c|d")]
    [Arguments("count(array:foot([ 1, () ]))", "0")]
    [Arguments("deep-equal(array:trunk([ 5, 6, 7, 8 ]), [ 5, 6, 7 ])", "true")]
    [Arguments("array:size(array:trunk([ 5 ]))", "0")]
    [Arguments("array:size(array:trunk([ () ]))", "0")]
    [Arguments("deep-equal(array:trunk([ (1, 2), 3, (4, 5) ]), [ (1, 2), 3 ])", "true")]
    // array:build, the examples of the draft
    [Arguments("deep-equal(array:build(1 to 5), [ 1, 2, 3, 4, 5 ])", "true")]
    [Arguments("deep-equal(array:build(1 to 5, fn { 2 * . }), [ 2, 4, 6, 8, 10 ])", "true")]
    [Arguments(
        "deep-equal(array:build(1 to 5, fn { 1 to . }), [ 1, (1, 2), (1, 2, 3), (1, 2, 3, 4), (1, 2, 3, 4, 5) ])",
        "true"
    )]
    [Arguments(
        "deep-equal(array:build(('red', 'green', 'blue'), characters#1), [ ('r', 'e', 'd'), ('g', 'r', 'e', 'e', 'n'), ('b', 'l', 'u', 'e') ])",
        "true"
    )]
    [Arguments("array:size(array:get(array:build(1 to 5, fn { array { 1 to . } }), 3))", "3")]
    [Arguments(
        "array:items(array:build((65 to 72) ! char(.), fn($char, $pos) { if ($pos mod 2 = 0) then lower-case($char) else $char }))",
        "A|b|C|d|E|f|G|h"
    )]
    [Arguments("array:size(array:build(()))", "0")]
    [Arguments("array:size(array:build((), fn { error() }))", "0")]
    [Arguments("deep-equal(array:build((1, 2, 3), ()), [ 1, 2, 3 ])", "true")]
    [Arguments("array:size(array:build((1, 2, 3), fn { () }))", "3")]
    [Arguments("count(array:get(array:build((1, 2, 3), fn { () }), 2))", "0")]
    [Arguments("array:build(parse-xml('<a><b/><c/></a>')/a/*) ! array:size(.)", "2")]
    [Arguments("array:build(parse-xml('<a><b/><c/></a>')/a/*) ! (array:get(., 2) ! name(.))", "c")]
    [Arguments("array:build(1 to 3, action := fn { . * . }) ! array:items(.)", "1|4|9")]
    [Arguments("array:build([ 1, 2 ]) ! array:size(.)", "1")]
    // array:split
    [Arguments("count(array:split([]))", "0")]
    [Arguments("array:split([ () ]) ! array:size(.)", "1")]
    [Arguments("count(array:split([ 1 to 5 ]))", "1")]
    [Arguments("array:split([ 1 to 5 ]) ! count(array:get(., 1))", "5")]
    [Arguments("array:split(array { 1 to 5 }) ! array:get(., 1)", "1|2|3|4|5")]
    [Arguments("array:split(array { 1 to 5 }) ! array:size(.)", "1|1|1|1|1")]
    [Arguments("array:split([ (1, 1), (2, 4), (3, 9), (4, 16), (5, 25) ]) ! sum(array:items(.))", "2|6|12|20|30")]
    [Arguments("deep-equal(array:join(array:split([ 'any array' ])), [ 'any array' ])", "true")]
    [Arguments("array:size(array:join(array:split([])))", "0")]
    // array:sort-by, the examples of the draft
    [Arguments("deep-equal(array:sort-by([ 1, 4, 6, 5, 3 ], map {}), [ 1, 3, 4, 5, 6 ])", "true")]
    [Arguments(
        "array:items(array:sort-by([ 1, 4, 4e0, 6, 5, 3 ], map { 'order': 'descending' })) ! string(.)",
        "6|5|4|4|3|1"
    )]
    [Arguments(
        "array:items(array:sort-by([ (1, 4, 3), 4, (5, 6), 2 ], (map { 'key': count#1 }, map {})))",
        "2|4|5|6|1|4|3"
    )]
    // array:sort-by, the defaults, the stability, the collations, and the empty key
    [Arguments("array:items(array:sort-by([ 3, 1, 2 ], ()))", "1|2|3")]
    [Arguments("array:items(array:sort-by([ 3, 1, 2 ], map { 'order': 'ascending' }))", "1|2|3")]
    [Arguments(
        "array:items(array:sort-by([ 'b', 'a', 'c' ], map { 'collation': 'http://www.w3.org/2005/xpath-functions/collation/codepoint' }))",
        "a|b|c"
    )]
    [Arguments(
        "array:items(array:sort-by([ 'b', 'A', 'a', 'B' ], map { 'collation': '" + HtmlCollation + "' }))",
        "A|a|b|B"
    )]
    [Arguments(
        "array:items(array:sort-by([ 'b', 'A', 'a', 'B' ], map { 'collation': '"
            + HtmlCollation
            + "', 'order': 'descending' }))",
        "b|B|A|a"
    )]
    [Arguments("array:items(array:sort-by([ 'b', 'A', 'a', 'B' ], ()))", "A|B|a|b")]
    [Arguments(
        "array:items(array:sort-by([ [ 'a', 1 ], [ 'b', 2 ], [ 'c', 1 ] ], map { 'key': fn($m) { array:get($m, 2) }, 'order': 'descending' }) ! array:get(., 1))",
        "b|a|c"
    )]
    [Arguments(
        "array:items(array:sort-by([ [ 'a', 1 ], [ 'b', 2 ], [ 'c', 1 ] ], map { 'key': fn($m) { array:get($m, 2) } }) ! array:get(., 1))",
        "a|c|b"
    )]
    [Arguments(
        "array:items(array:sort-by([ [ 'a', 1, 'x' ], [ 'b', 1, 'y' ], [ 'c', 0, 'z' ] ], (map { 'key': fn($m) { array:get($m, 2) } }, map { 'key': fn($m) { array:get($m, 3) }, 'order': 'descending' })) ! array:get(., 1))",
        "c|b|a"
    )]
    [Arguments("array:size(array:sort-by([ 3, (), 1 ], map {}))", "3")]
    [Arguments("empty(array:get(array:sort-by([ 3, (), 1 ], map {}), 1))", "true")]
    [Arguments("empty(array:get(array:sort-by([ 3, (), 1 ], map { 'order': 'descending' }), 3))", "true")]
    [Arguments("array:items(array:sort-by([ 3, (), 1 ], map {}))", "1|3")]
    [Arguments("array:items(array:sort-by([ (2, 1), (1, 9), (1, 2) ], map {}))", "1|2|1|9|2|1")]
    [Arguments("array:size(array:sort-by([], map {}))", "0")]
    [Arguments(
        "array:items(array:sort-by(array { parse-xml('<r><e>b</e><e>a</e></r>')//e }, map {})) ! string(.)",
        "a|b"
    )]
    [Arguments(
        "array:items(array:sort-by([ 2, xs:untypedAtomic('10'), 3 ], map { 'key': fn($m) { xs:double($m) } })) ! string(.)",
        "2|3|10"
    )]
    [Arguments("array:items(array:sort-by([ xs:double('NaN'), 1, -1 ], map {})) ! string(.)", "NaN|-1|1")]
    // array:sort-with, the examples of the draft
    [Arguments("deep-equal(array:sort-with([ 1, 4, 6, 5, 3 ], compare#2), [ 1, 3, 4, 5, 6 ])", "true")]
    [Arguments("deep-equal(array:sort-with([ 1, 4, 6, 5, 3 ], fn($a, $b) { $a - $b }), [ 1, 3, 4, 5, 6 ])", "true")]
    [Arguments(
        "array:items(array:sort-with([ 1, 4, 4e0, 6, 5, 3 ], fn($a, $b) { compare($b, $a) })) ! string(.)",
        "6|5|4|4|3|1"
    )]
    [Arguments(
        "array:items(array:sort-with([ map { 'a': 1, 'b': 20 }, map { 'a': 5, 'b': 12 }, map { 'a': 1, 'b': 3 } ], (fn($x, $y) { compare($x?a, $y?a) }, fn($x, $y) { compare($x?b, $y?b) }))) ! map:get(., 'b')",
        "3|20|12"
    )]
    // array:sort-with, the empty array, the comparators that are called, and the members that are sequences
    [Arguments("array:size(array:sort-with([], compare#2))", "0")]
    [Arguments("array:size(array:sort-with([ 1 ], fn($a, $b) { error() }))", "1")]
    [Arguments("array:items(array:sort-with([ 2, 1 ], (compare#2, fn($a, $b) { error() })))", "1|2")]
    [Arguments("array:items(array:sort-with([ 2, 1, 3 ], fn($a, $b) { 0 }))", "2|1|3")]
    [Arguments(
        "array:items(array:sort-with([ (2, 2), 1, (1, 1) ], fn($a, $b) { count($a) - count($b) }))",
        "1|2|2|1|1"
    )]
    // array:items, the examples of the draft
    [Arguments("array:items([ 'one', 'two', 'three' ])", "one|two|three")]
    [Arguments("array:items([ 'one', ('two', 'three') ])", "one|two|three")]
    [Arguments("array:items([ 'one', ('two', 'three'), () ])", "one|two|three")]
    [Arguments("count(array:items([ 'one', [ 'two', 'three' ] ]))", "2")]
    [Arguments(
        "array:items([ (), 1, (2 to 4), [ 5 ] ]) ! (if (. instance of array(*)) then 'A' else string(.))",
        "1|2|3|4|A"
    )]
    [Arguments("count(array:items([]))", "0")]
    [Arguments("deep-equal(array:items([ 1, [ 2 ] ]), [ 1, [ 2 ] ]?*)", "true")]
    public async Task Functions_FollowTheSpecificationExamples(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("array:empty(1)", "XPTY0004")]
    [Arguments("array:empty(map {})", "XPTY0004")]
    [Arguments("array:empty(())", "XPTY0004")]
    [Arguments("array:index-of(1, 1)", "XPTY0004")]
    [Arguments("array:index-of([ 1 ], 1, 'http://example.com/unknown-collation')", "FOCH0002")]
    [Arguments("array:index-where(1, boolean#1)", "XPTY0004")]
    [Arguments("array:index-where([ 1 ], 1)", "XPTY0004")]
    [Arguments("array:index-where([ 1 ], fn($m, $p, $x) { true() })", "XPTY0004")]
    [Arguments("array:index-where([ 1 ], fn($m) { 'yes' })", "XPTY0004")]
    [Arguments("array:index-where([ 1 ], fn($m) { (true(), true()) })", "XPTY0004")]
    [Arguments("array:slice(1)", "XPTY0004")]
    [Arguments("array:slice([ 1 ], 'a')", "XPTY0004")]
    [Arguments("array:slice([ 1 ], (1, 2))", "XPTY0004")]
    [Arguments("array:slice([ 1 ], 1, 1.5)", "XPTY0004")]
    [Arguments("array:foot([])", "FOAY0001")]
    [Arguments("array:foot(1)", "XPTY0004")]
    [Arguments("array:trunk([])", "FOAY0001")]
    [Arguments("array:trunk(())", "XPTY0004")]
    [Arguments("array:build((1, 2), 5)", "XPTY0004")]
    [Arguments("array:build((1, 2), fn($a, $b, $c) { $a })", "XPTY0004")]
    [Arguments("array:split(1)", "XPTY0004")]
    [Arguments("array:sort-by(1, ())", "XPTY0004")]
    [Arguments("array:sort-by([ 1 ], 5)", "XPTY0004")]
    [Arguments("array:sort-by([ 1, 'a' ], map {})", "XPTY0004")]
    [Arguments("array:sort-by([ 1, 2 ], map { 'order': 'sideways' })", "XPTY0004")]
    [Arguments("array:sort-by([ 1, 2 ], map { 'collation': 5 })", "XPTY0004")]
    [Arguments("array:sort-by([ 1, 2 ], map { 'key': 5 })", "XPTY0004")]
    [Arguments("array:sort-by([ 1, 2 ], map { 'collation': 'http://example.com/unknown-collation' })", "FOCH0002")]
    [Arguments("array:sort-by([ 'a', 'b' ], map { 'key': fn($m) { map {} } })", "FOTY0013")]
    [Arguments("array:sort-by([ QName('urn:a', 'x'), QName('urn:a', 'y') ], map {})", "XPTY0004")]
    [Arguments("array:sort-with(1, compare#2)", "XPTY0004")]
    [Arguments("array:sort-with([ 1, 2 ], ())", "XPTY0004")]
    [Arguments("array:sort-with([ 1, 2 ], 5)", "XPTY0004")]
    [Arguments("array:sort-with([ 1, 2 ], (compare#2, 5))", "XPTY0004")]
    [Arguments("array:sort-with([ 1, 2 ], fn($a, $b) { 'x' })", "XPTY0004")]
    [Arguments("array:sort-with([ 1, 2 ], fn($a, $b) { () })", "XPTY0004")]
    [Arguments("array:sort-with([ 1, 2 ], fn($a, $b) { 1.5 })", "XPTY0004")]
    [Arguments("array:sort-with([ 1, 2 ], fn($a) { 1 })", "XPTY0004")]
    [Arguments("array:sort-with([ 1, 1 ], (compare#2, fn($a, $b) { error() }))", "FOER0000")]
    [Arguments("array:sort-with([ 1, 2 ], fn($a, $b) { 1 div 0 })", "FOAR0001")]
    [Arguments("array:items(1)", "XPTY0004")]
    [Arguments("array:items(map {})", "XPTY0004")]
    [Arguments("array:index-of([ 1 ])", "XPST0017")]
    [Arguments("array:slice()", "XPST0017")]
    [Arguments("array:slice([ 1 ], 1, 1, 1, 1)", "XPST0017")]
    [Arguments("array:slice([ 1 ], stop := 2)", "XPST0017")]
    [Arguments("array:slice([ 1 ], 1, start := 2)", "XPST0017")]
    [Arguments("array:build()", "XPST0017")]
    [Arguments("array:sort-by([ 1 ])", "XPST0017")]
    public async Task Functions_RaiseTheErrorsOfTheDraft(string query, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo(code);
    }

    [Test]
    public async Task SortBy_IsStable_AndDoesNotReverseTheEqualMembersOfADescendingSort(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string input = "[ [ 'a', 1 ], [ 'b', 1 ], [ 'c', 2 ], [ 'd', 1 ] ]";
        var key = "'key': fn($m) { array:get($m, 2) }";

        await Assert
            .That(Run($"array:items(array:sort-by({input}, map {{ {key} }})) ! array:get(., 1)"))
            .IsEqualTo("a|b|d|c");
        await Assert
            .That(Run($"array:items(array:sort-by({input}, map {{ {key}, 'order': 'descending' }})) ! array:get(., 1)"))
            .IsEqualTo("c|a|b|d");
    }

    [Test]
    public async Task SortWith_IsStable_AndLeavesTheSourceUnchanged(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string input = "[ [ 'a', 1 ], [ 'b', 0 ], [ 'c', 1 ], [ 'd', 0 ] ]";
        const string byNumber = "fn($x, $y) { array:get($x, 2) - array:get($y, 2) }";

        await Assert
            .That(Run($"array:items(array:sort-with({input}, {byNumber})) ! array:get(., 1)"))
            .IsEqualTo("b|d|a|c");
        await Assert
            .That(
                Run(
                    $"let $in := {input} return (array:sort-with($in, {byNumber}) ! 1, array:items($in) ! array:get(., 1))"
                )
            )
            .IsEqualTo("1|a|b|c|d");
    }

    [Test]
    public async Task SortWith_CallsTheComparatorsInTheOrderOfTheMajorKey(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The second comparator only decides the members that the first one finds equal.
        await Assert
            .That(
                Run(
                    "array:items(array:sort-with([ [ 1, 'b' ], [ 0, 'z' ], [ 1, 'a' ] ], (fn($x, $y) { array:get($x, 1) - array:get($y, 1) }, fn($x, $y) { compare(array:get($x, 2), array:get($y, 2)) }))) ! (array:get(., 1) || array:get(., 2))"
                )
            )
            .IsEqualTo("0z|1a|1b");
    }
}
