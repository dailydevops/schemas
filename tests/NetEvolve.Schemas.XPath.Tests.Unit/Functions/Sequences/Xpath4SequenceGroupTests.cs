namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// The sequence functions that Functions and Operators 4.0 adds (qt4cg/qtspecs commit f0c99407, 2026-12-15): <c>fn:identity</c>,
/// <c>fn:void</c>, <c>fn:insert-separator</c>, <c>fn:slice</c>, <c>fn:atomic-equal</c>, <c>fn:duplicate-values</c>,
/// <c>fn:starts-with-subsequence</c>, <c>fn:ends-with-subsequence</c>, and <c>fn:contains-subsequence</c>. Each is visible in XPath 4.0 only.
/// <c>fn:foot</c>, <c>fn:trunk</c>, <c>fn:items-at</c>, <c>fn:replicate</c>, <c>fn:all-equal</c>, and <c>fn:all-different</c> are covered by
/// <c>Xpath4SequenceFunctionTests</c>.
/// </summary>
public class Xpath4SequenceGroupTests
{
    private const string HtmlCollation = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";

    [Test]
    [Arguments("identity", 1, 1)]
    [Arguments("void", 0, 1)]
    [Arguments("insert-separator", 2, 2)]
    [Arguments("slice", 1, 4)]
    [Arguments("atomic-equal", 2, 2)]
    [Arguments("duplicate-values", 1, 2)]
    [Arguments("starts-with-subsequence", 2, 3)]
    [Arguments("ends-with-subsequence", 2, 3)]
    [Arguments("contains-subsequence", 2, 3)]
    public async Task Registry_ResolvesEachArity_InXPath40Only(
        string local,
        int minArity,
        int maxArity,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var arity = 0; arity <= 5; arity++)
        {
            var expected = arity >= minArity && arity <= maxArity;
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V20)).IsFalse();
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V30)).IsFalse();
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V31)).IsFalse();
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V40)).IsEqualTo(expected);
        }
    }

    [Test]
    [Arguments("identity(1)")]
    [Arguments("void(1)")]
    [Arguments("void()")]
    [Arguments("insert-separator((1, 2), '|')")]
    [Arguments("slice((1, 2, 3))")]
    [Arguments("slice((1, 2, 3), 2)")]
    [Arguments("slice((1, 2, 3), 2, 3)")]
    [Arguments("slice((1, 2, 3), 1, 3, 2)")]
    [Arguments("atomic-equal(1, 1)")]
    [Arguments("duplicate-values((1, 1))")]
    [Arguments("duplicate-values((1, 1), ())")]
    [Arguments("starts-with-subsequence((1, 2), 1)")]
    [Arguments("ends-with-subsequence((1, 2), 2)")]
    [Arguments("contains-subsequence((1, 2), 2)")]
    public async Task Compile_InXPath31_ReturnsXpst0017_AndInXPath40Succeeds(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(query, XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(ArrayFixture.Code(query, XPathVersion.V30)).IsEqualTo("XPST0017");
        await Assert.That(ArrayFixture.Code(query, XPathVersion.V20)).IsEqualTo("XPST0017");
        await Assert.That(ArrayFixture.Code(query, XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    // fn:identity
    [Arguments("identity(0)", "0")]
    [Arguments("identity(1 to 10)", "1|2|3|4|5|6|7|8|9|10")]
    [Arguments("identity(())", "")]
    [Arguments("parse-xml('<a/>') ! (identity(/) is /)", "true")]
    [Arguments("for $f in (identity#1, void#1) return $f(123)", "123")]
    [Arguments("identity(('a', 'b'))", "a|b")]
    // fn:void
    [Arguments("void(1 to 1000000)", "")]
    [Arguments("void()", "")]
    [Arguments("void(())", "")]
    [Arguments("void#0()", "")]
    // fn:insert-separator
    [Arguments("insert-separator(1 to 5, '-')", "1|-|2|-|3|-|4|-|5")]
    [Arguments("insert-separator((), '|')", "")]
    [Arguments("insert-separator('A', '|')", "A")]
    [Arguments("insert-separator(1 to 3, ('\u2153', '\u2154'))", "1|\u2153|\u2154|2|\u2153|\u2154|3")]
    [Arguments("insert-separator(1 to 3, ())", "1|2|3")]
    [Arguments("count(insert-separator(1 to 4, '-'))", "7")]
    [Arguments(
        "let $hr := parse-xml('<hr/>')/hr return insert-separator(parse-xml('<d><p/><p/></d>')//p, $hr) ! name()",
        "p|hr|p"
    )]
    // fn:slice, the examples of the draft (input a b c d e)
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := 2, end := 4)", "b|c|d")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := 2)", "b|c|d|e")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), end := 2)", "a|b")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := 3, end := 3)", "c")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := 4, end := 3)", "d|c")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := 2, end := 5, step := 2)", "b|d")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := 5, end := 2, step := -2)", "e|c")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := 2, end := 5, step := -2)", "")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := 5, end := 2, step := 2)", "")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'))", "a|b|c|d|e")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), step := -1)", "e|d|c|b|a")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := -1)", "e")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := -3)", "c|d|e")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), end := -2)", "a|b|c|d")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := 2, end := -2)", "b|c|d")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := -2, end := 2)", "d|c|b")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := -4, end := -2)", "b|c|d")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := -2, end := -4)", "d|c|b")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := -4, end := -2, step := 2)", "b|d")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), start := -2, end := -4, step := -2)", "d|b")]
    [Arguments("slice(('a', 'b', 'c', 'd'), 0)", "a|b|c|d")]
    [Arguments("slice((1 to 5), step := 2)", "1|3|5")]
    [Arguments("slice('a', start := 2)", "a")]
    [Arguments("slice(('a', 'b', 'c', 'd', 'e'), end := 0)", "a|b|c|d|e")]
    // fn:slice, positional arities and the empty-sequence defaults
    [Arguments("slice((1 to 5), 2)", "2|3|4|5")]
    [Arguments("slice((1 to 5), 2, 4)", "2|3|4")]
    [Arguments("slice((1 to 5), 1, 5, 2)", "1|3|5")]
    [Arguments("slice((1 to 5), (), (), 2)", "1|3|5")]
    [Arguments("slice((1 to 5), (), 3)", "1|2|3")]
    [Arguments("slice((1 to 5), 4, ())", "4|5")]
    [Arguments("slice((1 to 5), (), (), ())", "1|2|3|4|5")]
    [Arguments("slice((), 2, 3)", "")]
    [Arguments("slice((), step := -1)", "")]
    [Arguments("slice((1 to 5), 9)", "5")]
    [Arguments("slice((1 to 5), -9, 2)", "1|2")]
    [Arguments("slice((1 to 5), 3, 1)", "3|2|1")]
    [Arguments("slice((1 to 6), 6, 1, -3)", "6|3")]
    [Arguments("slice((1 to 6), (), (), -2)", "6|4|2")]
    [Arguments("slice((1 to 6), 1, 6, 10)", "1")]
    [Arguments("slice(1 to 5, 1, 99999999999999999999)", "1|2|3|4|5")]
    [Arguments("slice(1 to 5, 99999999999999999999, 99999999999999999999)", "")]
    [Arguments("slice(1 to 5, 1, 5, 99999999999999999999)", "1")]
    [Arguments("slice(1 to 5, -99999999999999999999)", "1|2|3|4|5")]
    [Arguments("slice(1 to 5, step := -99999999999999999999)", "5")]
    [Arguments("slice(1 to 5, 99999999999999999999)", "5")]
    [Arguments("slice(1 to 5, end := -99999999999999999999)", "1")]
    // fn:atomic-equal, the examples of the draft
    [Arguments("atomic-equal('a', 'a')", "true")]
    [Arguments("atomic-equal('a', 'A')", "false")]
    [Arguments("atomic-equal('a', xs:untypedAtomic('a'))", "true")]
    [Arguments("atomic-equal('https://www.w3.org/', xs:anyURI('https://www.w3.org/'))", "true")]
    [Arguments("atomic-equal(3, 3)", "true")]
    [Arguments("atomic-equal(3, 3e0)", "true")]
    [Arguments("atomic-equal(3.1, 3.1e0)", "false")]
    [Arguments("atomic-equal(xs:double('NaN'), xs:float('NaN'))", "true")]
    [Arguments("atomic-equal(12, '12')", "false")]
    [Arguments("atomic-equal(xs:time('16:00:00Z'), xs:time('17:00:00+01:00'))", "true")]
    [Arguments("atomic-equal(xs:time('16:00:00Z'), xs:time('16:00:00'))", "false")]
    [Arguments("atomic-equal(xs:duration('PT1H'), xs:duration('PT60M'))", "true")]
    [Arguments("atomic-equal(xs:duration('PT0S'), xs:duration('P0Y'))", "true")]
    [Arguments("atomic-equal(xs:duration('P30D'), xs:duration('P1M'))", "false")]
    [Arguments("atomic-equal(xs:hexBinary(''), xs:base64Binary(''))", "true")]
    // fn:atomic-equal, further properties
    [Arguments("atomic-equal(xs:hexBinary('48656C6C6F'), xs:base64Binary('SGVsbG8='))", "true")]
    [Arguments("atomic-equal(xs:hexBinary('48'), xs:hexBinary('49'))", "false")]
    [Arguments("atomic-equal(xs:hexBinary('48'), xs:base64Binary('SQ=='))", "false")]
    [Arguments("atomic-equal(xs:double('NaN'), xs:double('NaN'))", "true")]
    [Arguments("atomic-equal(xs:double('NaN'), 1)", "false")]
    [Arguments("atomic-equal(xs:double('INF'), xs:float('INF'))", "true")]
    [Arguments("atomic-equal(xs:double('-INF'), xs:float('-INF'))", "true")]
    [Arguments("atomic-equal(xs:double('INF'), xs:double('-INF'))", "false")]
    [Arguments("atomic-equal(0e0, xs:double('-0'))", "true")]
    [Arguments("atomic-equal(0.5, 0.5e0)", "true")]
    [Arguments("atomic-equal(1, true())", "false")]
    [Arguments("atomic-equal(true(), true())", "true")]
    [Arguments("atomic-equal(true(), false())", "false")]
    [Arguments("atomic-equal(xs:date('2026-07-12'), xs:date('2026-07-12'))", "true")]
    [Arguments("atomic-equal(xs:date('2026-07-12'), xs:dateTime('2026-07-12T00:00:00'))", "false")]
    [Arguments("atomic-equal(xs:dateTime('2026-07-12T10:00:00Z'), xs:dateTime('2026-07-12T12:00:00+02:00'))", "true")]
    [Arguments("atomic-equal(xs:dateTime('2026-07-12T10:00:00'), xs:dateTime('2026-07-12T10:00:00Z'))", "false")]
    [Arguments("atomic-equal(xs:gYear('2026'), xs:gYear('2026'))", "true")]
    [Arguments("atomic-equal(xs:gYear('2026'), xs:gYearMonth('2026-01'))", "false")]
    [Arguments("atomic-equal(xs:QName('a'), xs:QName('a'))", "true")]
    [Arguments("atomic-equal(xs:QName('a'), xs:QName('b'))", "false")]
    [Arguments("atomic-equal(xs:float('0.1'), 0.1)", "false")]
    [Arguments("atomic-equal(1.0, 1)", "true")]
    [Arguments("atomic-equal('', '')", "true")]
    [Arguments("atomic-equal('a', 'a ')", "false")]
    [Arguments("atomic-equal(xs:untypedAtomic('1'), 1)", "false")]
    // fn:duplicate-values
    [Arguments("duplicate-values((1, 2, 3, 1.0, 1e0)) ! (. instance of xs:decimal)", "true")]
    [Arguments("duplicate-values(1 to 100)", "")]
    [Arguments("duplicate-values(())", "")]
    [Arguments("duplicate-values((1, 1, 1))", "1")]
    [Arguments("duplicate-values(('a', 'b', 'a', 'b', 'a'))", "a|b")]
    [Arguments("duplicate-values(('a', 'A'))", "")]
    [Arguments("duplicate-values(('a', 'A'), '" + HtmlCollation + "')", "A")]
    [Arguments("duplicate-values(('a', 'A'), ())", "")]
    [Arguments("duplicate-values(('1', 2))", "")]
    [Arguments("string(duplicate-values((xs:double('NaN'), xs:double('NaN'))))", "NaN")]
    [Arguments("duplicate-values((1, 2, 2, 3, 3, 3))", "2|3")]
    [Arguments("string-join(duplicate-values(('x', 'y', 'x')))", "x")]
    [Arguments("duplicate-values((1, 'a', 1, 'a')) instance of xs:anyAtomicType+", "true")]
    // fn:starts-with-subsequence
    [Arguments("starts-with-subsequence((), ())", "true")]
    // deep-equal, the default of the callback, compares function items that are neither maps nor arrays by equivalence (#3152)
    [Arguments("starts-with-subsequence((upper-case#1, 2), upper-case#1)", "true")]
    [Arguments("starts-with-subsequence((upper-case#1, 2), lower-case#1)", "false")]
    [Arguments("starts-with-subsequence(1 to 10, 1 to 5)", "true")]
    [Arguments("starts-with-subsequence(1 to 10, ())", "true")]
    [Arguments("starts-with-subsequence(1 to 10, 1 to 10)", "true")]
    [Arguments("starts-with-subsequence(1 to 10, 1)", "true")]
    [Arguments("starts-with-subsequence(1 to 10, 2)", "false")]
    [Arguments("starts-with-subsequence(1 to 3, 1 to 4)", "false")]
    [Arguments("starts-with-subsequence((), 1)", "false")]
    [Arguments("starts-with-subsequence(1 to 10, 101 to 105, fn($x, $y) { $x mod 100 = $y mod 100 })", "true")]
    [Arguments(
        "starts-with-subsequence(('A', 'B', 'C'), ('a', 'b'), fn($x, $y) { compare($x, $y, '"
            + HtmlCollation
            + "') eq 0 })",
        "true"
    )]
    [Arguments("starts-with-subsequence(10 to 20, 1 to 5, fn($x, $y) { $x gt $y })", "true")]
    [Arguments("starts-with-subsequence(('Alpha', 'Beta', 'Gamma'), ('A', 'B'), starts-with#2)", "true")]
    [Arguments(
        "starts-with-subsequence(('Alpha', 'Beta', 'Gamma', 'Delta'), 1 to 3, fn($x, $y) { ends-with($x, 'a') })",
        "true"
    )]
    [Arguments("starts-with-subsequence(('Alpha', 'Beta', 'Gam'), 1 to 3, fn($x, $y) { ends-with($x, 'a') })", "false")]
    [Arguments("starts-with-subsequence((1, 2), 5, fn($x) { $x = 1 })", "true")]
    [Arguments("starts-with-subsequence((1, 2), 5, fn($x) { $x = 2 })", "false")]
    [Arguments("starts-with-subsequence((1, 2), (5, 6), fn() { true() })", "true")]
    [Arguments("starts-with-subsequence((1, 2), (5, 6), fn() { false() })", "false")]
    [Arguments("starts-with-subsequence((1, 2), (1, 2), ())", "true")]
    [Arguments("starts-with-subsequence((1, 2), (1, 3), ())", "false")]
    [Arguments("starts-with-subsequence((1, 2), (1, 2), fn($x, $y) { () })", "false")]
    [Arguments("starts-with-subsequence(1 to 3, (), fn($x, $y) { error() })", "true")]
    [Arguments("starts-with-subsequence(1 to 3, 1 to 3, fn($x, $y) { $x eq $y or error() })", "true")]
    [Arguments("starts-with-subsequence((1, 2, 3), (9, 2), fn($x, $y) { $x eq $y })", "false")]
    [Arguments(
        "let $p := parse-xml('<doc><chap><p/><p/></chap></doc>')//p[2] return starts-with-subsequence($p/ancestor::*[1], $p/parent::*, fn($a, $b) { $a is $b })",
        "true"
    )]
    [Arguments("starts-with-subsequence(([1, 2], [3]), [1, 2])", "true")]
    [Arguments("starts-with-subsequence((map { 'a': 1 }, 2), map { 'a': 1 })", "true")]
    // fn:ends-with-subsequence
    [Arguments("ends-with-subsequence((), ())", "true")]
    [Arguments("ends-with-subsequence(1 to 10, 5 to 10)", "true")]
    [Arguments("ends-with-subsequence(1 to 10, ())", "true")]
    [Arguments("ends-with-subsequence(1 to 10, 1 to 10)", "true")]
    [Arguments("ends-with-subsequence(1 to 10, 10)", "true")]
    [Arguments("ends-with-subsequence(1 to 10, 9)", "false")]
    [Arguments("ends-with-subsequence(1 to 3, 0 to 3)", "false")]
    [Arguments("ends-with-subsequence((), 1)", "false")]
    [Arguments("ends-with-subsequence(1 to 10, 108 to 110, fn($x, $y) { $x mod 100 = $y mod 100 })", "true")]
    [Arguments(
        "ends-with-subsequence(('A', 'B', 'C'), ('b', 'c'), fn($x, $y) { compare($x, $y, '"
            + HtmlCollation
            + "') eq 0 })",
        "true"
    )]
    [Arguments("ends-with-subsequence(10 to 20, 1 to 5, fn($x, $y) { $x gt $y })", "true")]
    [Arguments("ends-with-subsequence(('Alpha', 'Beta', 'Gamma'), ('B', 'G'), starts-with#2)", "true")]
    [Arguments(
        "ends-with-subsequence(('Alpha', 'Beta', 'Gamma', 'Delta'), 1 to 2, fn($x, $y) { string-length($x) eq 5 })",
        "true"
    )]
    [Arguments(
        "let $p := parse-xml('<doc><chap><p/><p/></chap></doc>')//p[2] return ends-with-subsequence($p/ancestor::node()[last()], $p/root(), fn($a, $b) { $a is $b })",
        "true"
    )]
    [Arguments("ends-with-subsequence((1, 2, 3), (7, 8), fn($x) { $x ge 2 })", "true")]
    [Arguments("ends-with-subsequence((1, 2, 3), (7, 8), fn($x) { $x ge 3 })", "false")]
    [Arguments("ends-with-subsequence((1, 2, 3), (7, 8), fn() { true() })", "true")]
    [Arguments("ends-with-subsequence((1, 2, 3), (2, 3), ())", "true")]
    [Arguments("ends-with-subsequence((1, 2, 3), (1, 2), ())", "false")]
    // fn:contains-subsequence
    [Arguments("contains-subsequence((), ())", "true")]
    [Arguments("contains-subsequence(1 to 10, 3 to 6)", "true")]
    [Arguments("contains-subsequence(1 to 10, (2, 4, 6))", "false")]
    [Arguments("contains-subsequence(1 to 10, ())", "true")]
    [Arguments("contains-subsequence(1 to 10, 1 to 10)", "true")]
    [Arguments("contains-subsequence(1 to 10, 5)", "true")]
    [Arguments("contains-subsequence(1 to 10, 11)", "false")]
    [Arguments("contains-subsequence(1 to 3, 1 to 4)", "false")]
    [Arguments("contains-subsequence((), 1)", "false")]
    [Arguments("contains-subsequence(1 to 10, 103 to 105, fn($x, $y) { $x mod 100 = $y mod 100 })", "true")]
    [Arguments(
        "contains-subsequence(('A', 'B', 'C', 'D'), ('b', 'c'), fn($x, $y) { compare($x, $y, '"
            + HtmlCollation
            + "') eq 0 })",
        "true"
    )]
    [Arguments(
        "let $chap := parse-xml('<doc><chap><h1/><p/><p/><footnote/></chap></doc>')//chap return contains-subsequence($chap ! child::*, $chap ! child::p, fn($a, $b) { $a is $b })",
        "true"
    )]
    [Arguments("contains-subsequence(10 to 20, (5, 3, 1), fn($x, $y) { $x gt $y })", "true")]
    [Arguments("contains-subsequence(('Alpha', 'Beta', 'Gamma', 'Delta'), ('B', 'G'), starts-with#2)", "true")]
    [Arguments(
        "contains-subsequence(('Zero', 'Alpha', 'Beta', 'Gamma', 'Delta', 'Epsilon'), 1 to 4, fn($x, $y) { ends-with($x, 'a') })",
        "true"
    )]
    [Arguments(
        "contains-subsequence(('Zero', 'Alpha', 'Beta', 'Gamma', 'Delta', 'Epsilon'), 1 to 5, fn($x, $y) { ends-with($x, 'a') })",
        "false"
    )]
    [Arguments("contains-subsequence((1, 2, 3), 9, fn($x) { $x = 2 })", "true")]
    [Arguments("contains-subsequence((1, 2, 3), 9, fn() { false() })", "false")]
    [Arguments("contains-subsequence((1, 2, 3), (9, 9), fn() { true() })", "true")]
    [Arguments("contains-subsequence((1, 2, 1, 2, 3), (1, 2, 3), ())", "true")]
    [Arguments("contains-subsequence((1, 2, 1, 2), (2, 2), ())", "false")]
    [Arguments("contains-subsequence((1, 2, 3), (3), fn($x, $y) { () })", "false")]
    public async Task Functions_FollowTheSpecificationExamples(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = ArrayFixture.TryCompile(query, XPathVersion.V40, out var diagnostic)
            ?? throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        using var context = new NetEvolve.Schemas.XPath.Context.XPathEvaluationContext();
        var actual = Delta3Harness.Show(compiled.Evaluate(context));

        await Assert.That(actual).IsEqualTo(expected);
    }

    [Test]
    // wrong types and cardinality of the arguments
    [Arguments("atomic-equal((), 1)", "XPTY0004")]
    [Arguments("atomic-equal(1, ())", "XPTY0004")]
    [Arguments("atomic-equal((1, 2), 1)", "XPTY0004")]
    [Arguments("atomic-equal(1, map {})", "FOTY0013")]
    [Arguments("slice((1, 2, 3), 'a')", "XPTY0004")]
    [Arguments("slice((1, 2, 3), 1, 2.5)", "XPTY0004")]
    [Arguments("slice((1, 2, 3), (1, 2))", "XPTY0004")]
    [Arguments("slice((1, 2, 3), 1, 2, 'x')", "XPTY0004")]
    [Arguments("duplicate-values((1, 2), 3)", "XPTY0004")]
    [Arguments("duplicate-values((1, 2), ('a', 'b'))", "XPTY0004")]
    [Arguments("duplicate-values((1, 2), 'http://example.org/no-such-collation')", "FOCH0002")]
    [Arguments("duplicate-values(('a', 'b'), 'http://example.org/no-such-collation')", "FOCH0002")]
    // the callback of the subsequence functions
    [Arguments("starts-with-subsequence((1, 2), 1, 7)", "XPTY0004")]
    [Arguments("starts-with-subsequence((1, 2), 1, 'eq')", "XPTY0004")]
    [Arguments("starts-with-subsequence((1, 2), 1, fn($x, $y, $z) { true() })", "XPTY0004")]
    [Arguments("starts-with-subsequence((1, 2), 1, fn($x, $y) { 1 })", "XPTY0004")]
    [Arguments("starts-with-subsequence((1, 2), 1, fn($x, $y) { (true(), true()) })", "XPTY0004")]
    [Arguments("starts-with-subsequence((1, 2), 1, fn($x, $y) { 'true' })", "XPTY0004")]
    [Arguments("starts-with-subsequence((1, 2), 1, (deep-equal#2, deep-equal#2))", "XPTY0004")]
    [Arguments("ends-with-subsequence((1, 2), 2, 7)", "XPTY0004")]
    [Arguments("ends-with-subsequence((1, 2), 2, fn($x, $y) { 1 })", "XPTY0004")]
    [Arguments("contains-subsequence((1, 2), 2, 7)", "XPTY0004")]
    [Arguments("contains-subsequence((1, 2), 2, fn($x, $y) { 1 })", "XPTY0004")]
    // an error raised by the callback is not caught
    [Arguments("starts-with-subsequence((1, 2), 1, fn($x, $y) { error() })", "FOER0000")]
    [Arguments("ends-with-subsequence((1, 2), 2, fn($x, $y) { error() })", "FOER0000")]
    [Arguments("contains-subsequence((1, 2), 2, fn($x, $y) { error() })", "FOER0000")]
    public async Task Functions_RaiseTheErrorsOfTheDraft(string query, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(query, XPathVersion.V40)).IsEqualTo(code);
    }

    [Test]
    [Arguments("identity(1)", "xs:integer")]
    [Arguments("void(1)", "empty-sequence()")]
    [Arguments("slice((1, 2), 1)", "xs:integer*")]
    [Arguments("atomic-equal(1, 1)", "xs:boolean")]
    [Arguments("duplicate-values((1, 2))", "xs:anyAtomicType*")]
    [Arguments("starts-with-subsequence((1, 2), 1)", "xs:boolean")]
    [Arguments("ends-with-subsequence((1, 2), 1)", "xs:boolean")]
    [Arguments("contains-subsequence((1, 2), 1)", "xs:boolean")]
    public async Task Compile_InXPath40_AcceptsTheDeclaredResultType(
        string query,
        string type,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code($"({query}) instance of {type}", XPathVersion.V40)).IsEqualTo(string.Empty);
        await Assert.That(ArrayFixture.Code($"({query}) treat as {type}", XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("identity(input := 1)", "1")]
    [Arguments("void(input := 1)", "")]
    [Arguments("insert-separator(separator := '-', input := (1, 2))", "1|-|2")]
    [Arguments("slice(input := (1, 2, 3, 4, 5), start := 2, end := 3)", "2|3")]
    [Arguments("slice((1, 2, 3, 4, 5), end := 2)", "1|2")]
    [Arguments("slice((1, 2, 3, 4, 5), step := -1)", "5|4|3|2|1")]
    [Arguments("slice((1, 2, 3, 4, 5), start := 2, step := 2)", "2|4")]
    [Arguments("slice((1, 2, 3, 4, 5), 2, step := 2)", "2|4")]
    [Arguments("atomic-equal(value2 := 1, value1 := 1.0)", "true")]
    [Arguments("duplicate-values(values := (1, 1), collation := ())", "1")]
    [Arguments("starts-with-subsequence(subsequence := 1, input := (1, 2))", "true")]
    [Arguments("ends-with-subsequence((1, 2), subsequence := 2, compare := fn($a, $b) { $a = $b })", "true")]
    [Arguments("contains-subsequence((1, 2, 3), (2, 3), compare := deep-equal#2)", "true")]
    public async Task KeywordArguments_AreKnownForTheNewFunctions(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = ArrayFixture.TryCompile(query, XPathVersion.V40, out var diagnostic)
            ?? throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        using var context = new NetEvolve.Schemas.XPath.Context.XPathEvaluationContext();

        await Assert.That(Delta3Harness.Show(compiled.Evaluate(context))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("slice((1, 2, 3), begin := 1)")]
    [Arguments("slice((1, 2, 3), 1, start := 2)")]
    [Arguments("atomic-equal(1, value1 := 1)")]
    [Arguments("insert-separator((1, 2), input := (3))")]
    public async Task KeywordArguments_UnknownOrRepeatedNames_AreStaticErrors(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(query, XPathVersion.V40)).IsEqualTo("XPST0017");
    }

    [Test]
    [Arguments("identity#1")]
    [Arguments("void#0")]
    [Arguments("void#1")]
    [Arguments("slice#1")]
    [Arguments("slice#4")]
    [Arguments("atomic-equal#2")]
    [Arguments("duplicate-values#2")]
    [Arguments("starts-with-subsequence#3")]
    public async Task NamedFunctionReferences_ResolveInXPath40Only(
        string reference,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code($"function-arity({reference})", XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(ArrayFixture.Code($"function-arity({reference})", XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task InsertSeparator_FailsBeforeItBuildsAnImpossiblyLargeResult(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = ArrayFixture.TryCompile(
            "insert-separator(1 to 100000, 1 to 100000)",
            XPathVersion.V40,
            out var diagnostic
        ) ?? throw new InvalidOperationException($"does not compile: {diagnostic.Code}");
        using var context = new NetEvolve.Schemas.XPath.Context.XPathEvaluationContext
        {
            Limits = NetEvolve.Schemas.XPath.Limits.XPathLimits.Default.WithMaxSequenceSize(1000),
        };

        var failure = await Assert.That(() => compiled.Evaluate(context)).Throws<XPathException>();
        await Assert.That(failure!.Diagnostic.Code).IsNotEqualTo(string.Empty);
    }

    [Test]
    public async Task InsertSeparator_StaysWithinTheLimitOfTheSequenceSize(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = ArrayFixture.TryCompile(
            "count(insert-separator(1 to 10, ('a', 'b')))",
            XPathVersion.V40,
            out _
        )!;
        using var context = new NetEvolve.Schemas.XPath.Context.XPathEvaluationContext
        {
            Limits = NetEvolve.Schemas.XPath.Limits.XPathLimits.Default.WithMaxSequenceSize(28),
        };

        await Assert.That(Delta3Harness.Show(compiled.Evaluate(context))).IsEqualTo("28");
    }

    [Test]
    public async Task Slice_ChargesAndCompletesOnALargeInput(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = ArrayFixture.TryCompile(
            "count(slice(1 to 100000, 1, 100000, 7)) || ':' || foot(slice(1 to 100000, step := -3))",
            XPathVersion.V40,
            out var diagnostic
        ) ?? throw new InvalidOperationException($"does not compile: {diagnostic.Code}");
        using var context = new NetEvolve.Schemas.XPath.Context.XPathEvaluationContext();

        await Assert.That(Delta3Harness.Show(compiled.Evaluate(context))).IsEqualTo("14286:1");
    }
}
