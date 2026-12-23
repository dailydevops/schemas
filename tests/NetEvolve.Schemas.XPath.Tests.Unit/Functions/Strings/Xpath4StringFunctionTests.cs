namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Strings;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// The string functions that Functions and Operators 4.0 adds (qt4cg/qtspecs commit f0c99407, 2026-12-15): <c>fn:trim-space</c>,
/// <c>fn:index-of-substring</c>, <c>fn:substring-before-last</c>, <c>fn:substring-after-last</c>, <c>fn:char</c>, <c>fn:characters</c>,
/// <c>fn:graphemes</c>, <c>fn:pad-string</c>, <c>fn:collation</c>, and <c>fn:collation-available</c>. Each is visible in XPath 4.0 only.
/// </summary>
public class Xpath4StringFunctionTests
{
    private const string HtmlCollation = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";

    [Test]
    [Arguments("trim-space", 0, 2)]
    [Arguments("index-of-substring", 2, 2)]
    [Arguments("substring-before-last", 2, 3)]
    [Arguments("substring-after-last", 2, 3)]
    [Arguments("char", 1, 1)]
    [Arguments("characters", 1, 1)]
    [Arguments("graphemes", 1, 1)]
    [Arguments("pad-string", 2, 3)]
    [Arguments("collation", 1, 1)]
    [Arguments("collation-available", 1, 1)]
    public async Task Registry_ResolvesEachArity_InXPath40Only(
        string local,
        int minArity,
        int maxArity,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var arity = 0; arity <= 4; arity++)
        {
            var expected = arity >= minArity && arity <= maxArity;
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V20)).IsFalse();
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V30)).IsFalse();
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V31)).IsFalse();
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V40)).IsEqualTo(expected);
        }
    }

    [Test]
    [Arguments("trim-space(' a ')")]
    [Arguments("index-of-substring('a', 'a')")]
    [Arguments("substring-before-last('a', 'a')")]
    [Arguments("substring-after-last('a', 'a')")]
    [Arguments("char(65)")]
    [Arguments("characters('a')")]
    [Arguments("graphemes('a')")]
    [Arguments("pad-string('a', 3)")]
    [Arguments("collation(map {})")]
    [Arguments("collation-available('http://example.org/none')")]
    public async Task Compile_InXPath31_ReturnsXpst0017_AndInXPath40Succeeds(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(query, XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(ArrayFixture.Code(query, XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    // fn:trim-space, one case per arity and per option
    [Arguments("trim-space('  Albert  Camus  ')", "Albert  Camus")]
    [Arguments("trim-space('  Albert  Camus  ', map {})", "Albert  Camus")]
    [Arguments("trim-space('  Albert  Camus  ', ())", "Albert  Camus")]
    [Arguments("trim-space('  Albert  Camus  ', map { 'side': 'start' })", "Albert  Camus  ")]
    [Arguments("trim-space('  Albert  Camus  ', map { 'side': 'end' })", "  Albert  Camus")]
    [Arguments("trim-space('  Albert  Camus  ', map { 'side': 'both' })", "Albert  Camus")]
    [Arguments("trim-space(char(32) || char(10) || char(9) || char(13) || 'x' || char(13) || char(10))", "x")]
    [Arguments("string-length(trim-space(char(160) || 'x '))", "2")]
    [Arguments("trim-space(' ' || char(10) || char(9) || ' ')", "")]
    [Arguments("trim-space(())", "")]
    [Arguments("trim-space(12)", "12")]
    [Arguments("'  x ' ! trim-space()", "x")]
    [Arguments("'  x ' ! trim-space(.)", "x")]
    [Arguments("'  x ' ! trim-space(., map { 'side': 'end' })", "  x")]
    // fn:index-of-substring
    [Arguments("index-of-substring('banana', 'an')", "2|4")]
    [Arguments("index-of-substring('banana', 'a')", "2|4|6")]
    [Arguments("index-of-substring('banana', 'ana')", "2|4")]
    [Arguments("index-of-substring('banana', 'x')", "")]
    [Arguments("index-of-substring('abc', '')", "1|2|3|4")]
    [Arguments("foot(index-of-substring('2026-09-29', '-'))", "8")]
    [Arguments("index-of-substring((), 'a')", "")]
    [Arguments("index-of-substring((), ())", "1")]
    [Arguments("index-of-substring('', '')", "1")]
    [Arguments("index-of-substring('a' || char(119070) || 'b', 'b')", "3")]
    [Arguments("index-of-substring(char(119070) || char(119070), char(119070))", "1|2")]
    // fn:substring-before-last and fn:substring-after-last
    [Arguments("substring-before-last('a/b/c', '/')", "a/b")]
    [Arguments("substring-before-last('tattoo', 't')", "tat")]
    [Arguments("substring-before-last('aaa', 'aa')", "a")]
    [Arguments("substring-before-last('tattoo', 'x')", "")]
    [Arguments("substring-before-last('tattoo', '')", "tattoo")]
    [Arguments("substring-before-last((), ())", "")]
    [Arguments("substring-before-last('A-b-B-c', 'b', '" + HtmlCollation + "')", "A-b-")]
    [Arguments("substring-before-last('A-b-B-c', 'b', ())", "A-")]
    [Arguments(
        "substring-before-last('a' || char(119070) || 'b' || char(119070), char(119070))",
        "a" + "\U0001D11E" + "b"
    )]
    [Arguments("substring-after-last('a/b/c', '/')", "c")]
    [Arguments("substring-after-last('archive.tar.gz', '.')", "gz")]
    [Arguments("substring-after-last('aaa', 'aa')", "")]
    [Arguments("substring-after-last('tattoo', 'x')", "")]
    [Arguments("substring-after-last('tattoo', '')", "")]
    [Arguments("substring-after-last((), 'a')", "")]
    [Arguments("substring-after-last('A-b-B-c', 'b', '" + HtmlCollation + "')", "-c")]
    [Arguments("substring-after-last('A-b-B-c', 'b', ())", "-B-c")]
    // fn:char
    [Arguments("char('aacute')", "\u00E1")]
    [Arguments("char('eth')", "\u00F0")]
    [Arguments("char('pi')", "\u03C0")]
    [Arguments("char('nbsp')", "\u00A0")]
    [Arguments("char(9) = codepoints-to-string(9)", "true")]
    [Arguments("char('\\t') = codepoints-to-string(9)", "true")]
    [Arguments("char('\\n') = codepoints-to-string(10)", "true")]
    [Arguments("char('\\r') = codepoints-to-string(13)", "true")]
    [Arguments("char(32)", " ")]
    [Arguments("char(119242)", "\U0001D1CA")]
    [Arguments("char('NotEqualTilde') = codepoints-to-string((8770, 824))", "true")]
    [Arguments("char(xs:untypedAtomic('amp'))", "&")]
    // fn:characters
    [Arguments("characters('Th\u00E9r\u00E8se')", "T|h|\u00E9|r|\u00E8|s|e")]
    [Arguments("characters('')", "")]
    [Arguments("characters(())", "")]
    [Arguments("characters('Banana') => index-of('a')", "2|4|6")]
    [Arguments("characters('stretch') => string-join('-')", "s-t-r-e-t-c-h")]
    [Arguments("'Banana' => characters() => reverse() => string-join()", "ananaB")]
    [Arguments("count(characters('a' || char(119070) || 'b'))", "3")]
    // fn:graphemes
    [Arguments("count(graphemes('a' || char(776) || 'b'))", "2")]
    [Arguments("graphemes('') ", "")]
    [Arguments("graphemes(())", "")]
    [Arguments("count(graphemes(char('\\r') || char('\\n')))", "1")]
    [Arguments("count(graphemes(char(128118) || char(8205) || char(128721)))", "1")]
    [Arguments("count(graphemes('\u0915\u0924'))", "2")]
    [Arguments("count(graphemes('\u0915' || char(2364) || char(8205) || char(2381) || '\u0924'))", "1")]
    [Arguments("graphemes('abc')", "a|b|c")]
    // fn:pad-string
    [Arguments("pad-string('abc', 6)", "abc   ")]
    [Arguments("pad-string('abc', 6, map {})", "abc   ")]
    [Arguments("pad-string('abc', 6, ())", "abc   ")]
    [Arguments("pad-string('abc', 6, map { 'side': 'start' })", "   abc")]
    [Arguments("pad-string('abc', 6, map { 'side': 'end' })", "abc   ")]
    [Arguments("pad-string('abc', 7, map { 'side': 'both', 'padding': '*' })", "**abc**")]
    [Arguments("pad-string('abc', 8, map { 'side': 'both', 'padding': '*' })", "**abc***")]
    [Arguments("pad-string('x', 5, map { 'padding': '0123456789', 'side': 'start' })", "0123x")]
    [Arguments("pad-string('x', 8, map { 'padding': '0123456789', 'side': 'both' })", "012x0123")]
    [Arguments("pad-string(xs:date('2026-07-12'), 14, map { 'padding': '.', 'side': 'both' })", "..2026-07-12..")]
    [Arguments("pad-string('Chapter 1', 20, map { 'padding': '.' })", "Chapter 1...........")]
    [Arguments("pad-string((), 5, map { 'padding': '*' })", "*****")]
    [Arguments("pad-string('abcdef', 3)", "abcdef")]
    [Arguments("pad-string('abc', -4)", "abc")]
    [Arguments("pad-string('abc', 7, map { 'padding': 'ab' })", "abcabab")]
    [Arguments("pad-string('x', 3, map { 'padding': char(119070) })", "x\U0001D11E\U0001D11E")]
    [Arguments("pad-string(char(119070), 2, map { 'padding': 'ab' })", "\U0001D11Ea")]
    [Arguments("pad-string('x', 3, map { 'padding': xs:untypedAtomic('-') })", "x--")]
    [Arguments("pad-string('x', 3, map { 'padding': '-', 'side': xs:untypedAtomic('start') })", "--x")]
    [Arguments("pad-string('x', 3, map { xs:untypedAtomic('padding'): '-' })", "x--")]
    // fn:collation and fn:collation-available
    [Arguments("collation(map {})", "http://www.w3.org/2013/collation/UCA")]
    [Arguments("collation(map { 'lang': 'de' })", "http://www.w3.org/2013/collation/UCA?lang=de")]
    [Arguments(
        "collation(map { 'lang': 'de', 'strength': 'primary' })",
        "http://www.w3.org/2013/collation/UCA?lang=de;strength=primary"
    )]
    [Arguments(
        "collation(map { 'numeric': true(), 'caseLevel': false() })",
        "http://www.w3.org/2013/collation/UCA?caseLevel=no;numeric=yes"
    )]
    [Arguments(
        "collation(map { 'reorder': 'a;b=\u00E9' })",
        "http://www.w3.org/2013/collation/UCA?reorder=a%3Bb%3D%C3%A9"
    )]
    [Arguments("collation(map { 'lang': () })", "http://www.w3.org/2013/collation/UCA")]
    [Arguments("collation(map { 'lang': '' })", "http://www.w3.org/2013/collation/UCA")]
    [Arguments(
        "collation(map { 'lang': default-language() }) => starts-with('http://www.w3.org/2013/collation/UCA?lang=')",
        "true"
    )]
    [Arguments("collation-available('http://www.w3.org/2013/collation/UCA')", "true")]
    [Arguments("collation(map { 'strength': 'primary', 'caseLevel': true() }) => collation-available()", "true")]
    // Deviation from the example of the draft (true): this engine has no language tailoring, so a lang parameter is not recognized.
    [Arguments("collation-available('http://www.w3.org/2013/collation/UCA?lang=de')", "false")]
    [Arguments("collation(map { 'lang': 'de' }) => collation-available()", "false")]
    [Arguments("collation-available('http://www.w3.org/2013/collation/UCA?numeric=yes')", "false")]
    [Arguments("collation-available('http://www.w3.org/2005/xpath-functions/collation/codepoint')", "true")]
    [Arguments("collation-available('" + HtmlCollation + "')", "true")]
    [Arguments("collation-available('http://example.org/no-such-collation')", "false")]
    [Arguments("collation-available('http://www.w3.org/2013/collation/UCA?fallback=no;no-such-parameter=1')", "false")]
    [Arguments(
        "collation-available('http://www.w3.org/2013/collation/UCA?strength=primary;strength=secondary')",
        "false"
    )]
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
    // wrong cardinality and type
    [Arguments("trim-space((1, 2))", "XPTY0004")]
    [Arguments("trim-space()", "XPDY0002")]
    [Arguments("trim-space('a', map { 'side': 'middle' })", "XPTY0004")]
    [Arguments("trim-space('a', map { 'side': 1 })", "XPTY0004")]
    [Arguments("trim-space('a', map { 'unknown': 1 })", "XPTY0004")]
    [Arguments("trim-space('a', 1)", "XPTY0004")]
    [Arguments("index-of-substring(('a', 'b'), 'a')", "XPTY0004")]
    [Arguments("index-of-substring(1, 'a')", "XPTY0004")]
    [Arguments("substring-before-last('a', 'a', 'http://example.org/no-such-collation')", "FOCH0002")]
    [Arguments("substring-after-last('a', 'a', 'http://example.org/no-such-collation')", "FOCH0002")]
    [Arguments("substring-before-last(('a', 'b'), 'a')", "XPTY0004")]
    [Arguments("char(0)", "FOCH0001")]
    [Arguments("char(-1)", "FOCH0001")]
    [Arguments("char(57005)", "FOCH0001")]
    [Arguments("char(1114112)", "FOCH0001")]
    [Arguments("char(65534)", "FOCH0001")]
    [Arguments("char('')", "FOCH0001")]
    [Arguments("char('no-such-entity')", "FOCH0001")]
    [Arguments("char('Aacute ')", "FOCH0001")]
    [Arguments("char('&aacute;')", "FOCH0001")]
    [Arguments("char('\\b')", "FOCH0001")]
    [Arguments("char('\\f')", "FOCH0001")]
    [Arguments("char(1.5)", "XPTY0004")]
    [Arguments("char(true())", "XPTY0004")]
    [Arguments("char(())", "XPTY0004")]
    [Arguments("char((65, 66))", "XPTY0004")]
    [Arguments("characters(('a', 'b'))", "XPTY0004")]
    [Arguments("characters(1)", "XPTY0004")]
    [Arguments("graphemes(('a', 'b'))", "XPTY0004")]
    [Arguments("pad-string('a', 3, map { 'padding': '' })", "FORG0001")]
    [Arguments("pad-string('abc', 2, map { 'padding': '' })", "FORG0001")]
    [Arguments("pad-string('a', 3, map { 'padding': 1 })", "XPTY0004")]
    [Arguments("pad-string('a', 3, map { 'padding': () })", "XPTY0004")]
    [Arguments("pad-string('a', 3, map { 'side': 'middle' })", "XPTY0004")]
    [Arguments("pad-string('a', 3, map { 'unknown': 1 })", "XPTY0004")]
    [Arguments("pad-string('a', 3, 1)", "XPTY0004")]
    [Arguments("pad-string('a', 'b')", "XPTY0004")]
    [Arguments("pad-string('a', ())", "XPTY0004")]
    [Arguments("pad-string(('a', 'b'), 3)", "XPTY0004")]
    [Arguments("pad-string('a', 9223372036854775807)", "XP0006")]
    [Arguments("collation(map { 1: 'a' })", "XPTY0004")]
    [Arguments("collation(map { 'lang': [1, 2] })", "XPTY0004")]
    [Arguments("collation(())", "XPTY0004")]
    [Arguments("collation-available(())", "XPTY0004")]
    [Arguments("collation-available(1)", "XPTY0004")]
    public async Task Functions_RaiseTheErrorsOfTheDraft(string query, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(query, XPathVersion.V40)).IsEqualTo(code);
    }

    [Test]
    [Arguments("trim-space('a')", "xs:string")]
    [Arguments("index-of-substring('a', 'a')", "xs:integer*")]
    [Arguments("pad-string('a', 1)", "xs:string")]
    [Arguments("collation-available('a')", "xs:boolean")]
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
    [Arguments("contains(value := 'abc', substring := 'b')")]
    [Arguments("trim-space(value := ' a ', options := map { 'side': 'end' })")]
    [Arguments("pad-string(value := 'a', length := 3, options := map { 'side': 'start' })")]
    [Arguments("pad-string('a', length := 3)")]
    [Arguments("index-of-substring(substring := 'a', value := 'banana')")]
    [Arguments("substring-before-last(value := 'a/b', substring := '/', collation := ())")]
    [Arguments("substring-after-last('a/b', substring := '/')")]
    public async Task KeywordArguments_AreKnownForTheNewFunctions(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(query, XPathVersion.V40)).IsEqualTo(string.Empty);
    }
}
