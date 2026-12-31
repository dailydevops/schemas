namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Regex;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The XPath 4.0 rules of <c>fn:matches</c>, <c>fn:replace</c>, and <c>fn:tokenize</c> (Functions and Operators 4.0, qt4cg/qtspecs
/// commit f0c99407): zero-length matches, the empty sequence for the optional arguments, and a function item as the replacement.
/// The registrations of XPath 2.0, 3.0, and 3.1 keep their rules (#3354).
/// </summary>
public class Xpath40RegexRulesTests
{
    [Test]
    [Arguments("replace('a', '', 'b')", "bab")]
    [Arguments("replace('abc', '', '-')", "-a-b-c-")]
    [Arguments("replace('', '', '-')", "-")]
    [Arguments("replace('abracadabra', '.*?', '$1')", "abracadabra")]
    [Arguments("replace('W', '.*', '~')", "~~")]
    [Arguments("replace('a,b', '', 'c', 'm')", "cac,cbc")]
    public async Task Replace_ZeroLengthMatches_AreReplaced(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("string-join(tokenize('abba', '.?'), '|')", "||||")]
    [Arguments("count(tokenize('abba', '.?'))", "5")]
    [Arguments("string-join(tokenize('ab', 'a?'), '|')", "||b")]
    [Arguments("string-join(tokenize('xyz', ''), '|')", "x|y|z")]
    [Arguments("string-join(tokenize('xyz', '.??'), '|')", "x|y|z")]
    [Arguments("string-join(tokenize('Mary' || char(10) || 'Jones', '^', 'm'), '|')", "Mary\n|Jones")]
    [Arguments("string-join(tokenize('Mary' || char(10) || 'Jones', '$', 'm'), '|')", "Mary|\nJones")]
    [Arguments("string-join(tokenize('Mary' || char(10) || 'Jones', '^[\\s]*$', 'm'), '|')", "Mary\nJones")]
    [Arguments("count(tokenize('', ''))", "0")]
    public async Task Tokenize_ZeroLengthMatches_SplitTheInput(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("replace('a', '', 'b')")]
    [Arguments("tokenize('a', '')")]
    [Arguments("tokenize('a', 'x*')")]
    public async Task ZeroLengthMatch_BeforeXPath40_IsFORX0003(string expression)
    {
        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("FORX0003");
        }
    }

    [Test]
    [Arguments("matches('a', 'a', ())", "true")]
    [Arguments("matches('A', 'a', ('i'))", "true")]
    [Arguments("replace('a', 'a', ())", "")]
    [Arguments("replace('alphabet', 'a', 'X', ())", "XlphXbet")]
    [Arguments("replace('alphabet', 'a', (), 'i')", "lphbet")]
    [Arguments("replace('alphabet', 'a', flags := 'i')", "lphbet")]
    [Arguments("string-join(tokenize(' the long and short ', ()), '|')", "the|long|and|short")]
    [Arguments("string-join(tokenize(' the long and short ', (), 'xyz'), '|')", "the|long|and|short")]
    [Arguments("string-join(tokenize(' the long and short ', (), ()), '|')", "the|long|and|short")]
    [Arguments("string-join(tokenize(' the long and short ', '\\s', ()), '|')", "|the|long|and|short|")]
    [Arguments("string-join(tokenize('a b', flags := 'q'), '|')", "a|b")]
    [Arguments("string-join(tokenize(' a  b '), '|')", "a|b")]
    public async Task EmptySequence_IsAcceptedForTheOptionalArguments(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("matches('a', 'a', ())")]
    [Arguments("replace('a', 'a', ())")]
    [Arguments("tokenize('a', ())")]
    public async Task EmptySequence_BeforeXPath40_IsATypeError(string expression)
    {
        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("XPTY0004");
        }
    }

    [Test]
    [Arguments("replace('c', 'c', function($k, $g) { upper-case($k) })", "C")]
    [Arguments("replace('b', 'b', function($k, $g) { })", "")]
    [Arguments("replace('de', '.', function($k, $g) { $k || $k })", "ddee")]
    [Arguments("replace('Chapter 9', '[0-9]+', function($k, $g) { string(number($k) + 1) })", "Chapter 10")]
    [Arguments("replace('Part 3 Chapter 5', '[0-9]+', fn{string(number(.)+1)})", "Part 4 Chapter 6")]
    [Arguments("replace('X', '.', lower-case#1)", "x")]
    [Arguments("replace('AND so TO bed', '[A-Za-z]+', upper-case#1, 'i')", "AND SO TO BED")]
    [Arguments("replace('XYZ', '[XYZ]', fn(){'[*]'})", "[*][*][*]")]
    [Arguments("replace('W', '.*', function($k, $g) { '~' })", "~~")]
    [Arguments("replace('abracadabra', 'a(.)', fn{'a'||substring(.,2)||substring(.,2)})", "abbraccaddabbra")]
    [Arguments("replace('abracadabra', 'a', fn{'$1'}, 'q')", "$1br$1c$1d$1br$1")]
    [Arguments("replace('abracadabra', 'a', fn{'\\$1'})", "\\$1br\\$1c\\$1d\\$1br\\$1")]
    [Arguments("replace('a/b/c', '/', fn{'\\'})", "a\\b\\c")]
    [Arguments(
        "replace('A1 B234', '([A-Z]+)([0-9]+)', function($s, $g) { string-join(characters($g?2) ! ($g?1 || .)) })",
        "A1 B2B3B4"
    )]
    [Arguments("replace('A(0)B(1)C(0)D(9)', '(.)\\((\\d)\\)', function($s, $g) { $g?1[$g?2 != '0'] })", "BD")]
    [Arguments(
        "replace('chop first character ', '(.).*? ', fn($s, $g){substring-after($s, $g?1)})",
        "hop irst haracter "
    )]
    [Arguments("replace('12345678', '.(.)', fn($s, $g){replace($s, $g?1, '')})", "1357")]
    [Arguments("replace('X', '.', fn($s, $g){contains($s, $g?1)})", "true")]
    [Arguments("replace('ab', '(a)|(b)', function($s, $g) { string-join(map:keys($g) ! string(.), ',') })", "12")]
    [Arguments("replace('a', '(a)', function($s, $g) { string(map:contains($g, 0)) })", "false")]
    [Arguments("replace('a', 'a', function($s, $g) { string(map:contains($g, 1)) })", "false")]
    public async Task Replace_FunctionItem_ComputesTheReplacement(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("replace('abc', 'b', parse-xml('<r>x</r>')/r)", "axc")]
    [Arguments("replace('abc', 'b', parse-xml('<r a=\"y\"/>')/r/@a)", "ayc")]
    [Arguments("replace('abc', 'b', xs:untypedAtomic('u'))", "auc")]
    [Arguments("replace('abc', 'b', xs:anyURI('u'))", "auc")]
    [Arguments("replace('abc', '(b)', parse-xml('<r>[$1]</r>')/r)", "a[b]c")]
    [Arguments("regex('b')?replace('abc', fn{'x'})", "axc")]
    [Arguments("regex('b')?replace('abc', parse-xml('<r>x</r>')/r)", "axc")]
    public async Task Replace_Replacement_ConvertsLikeAString(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("replace('abc', 'b', (1, 2))", "XPTY0004")]
    [Arguments("replace('abc', 'b', ('x', 'y'))", "XPTY0004")]
    [Arguments("replace('abc', 'b', true())", "XPTY0004")]
    [Arguments("replace('abc', 'b', 1.5)", "XPTY0004")]
    [Arguments("replace('abc', 'b', (fn{'x'}, fn{'y'}))", "XPTY0004")]
    public async Task Replace_Replacement_OfAnotherTypeOrCardinality_IsATypeError(string expression, string expected) =>
        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("replace('abc', 'b', function($k, $g) { $k instance of xs:untypedAtomic })", "atruec")]
    [Arguments("replace('abc', '(b)', function($k, $g) { $g?1 instance of xs:untypedAtomic })", "atruec")]
    [Arguments("replace('abc', 'b', function($k, $g) { $g instance of map(*) })", "atruec")]
    public async Task Replace_FunctionItem_GetsUntypedAtomicArguments(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("replace('abc', 'b', function($a, $b, $c) { 'x' })", "XPTY0004")]
    [Arguments("replace('abc', 'b', function($k, $g) { map { } })", "FOTY0014")]
    [Arguments("replace('abc', 'b', 1)", "XPTY0004")]
    public async Task Replace_FunctionItem_Errors(string expression, string expected) =>
        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    public async Task Replace_FunctionItem_IsAnErrorBeforeXPath40()
    {
        foreach (var version in new[] { XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert
                .That(MapFixture.Code("replace('a', 'a', function($k, $g) { 'b' })", version))
                .IsEqualTo("FOTY0013");
        }
    }

    [Test]
    public async Task Replace_FunctionItem_IsNotCalledWithoutAMatch() =>
        await Assert.That(Run("replace('abc', 'x', function($k, $g) { error() })")).IsEqualTo("abc");

    [Test]
    public async Task Replace_FunctionItem_ErrorOfTheCallbackPropagates() =>
        await Assert
            .That(MapFixture.Code("replace('abc', 'b', function($k, $g) { error() })", XPathVersion.V40))
            .IsEqualTo("FOER0000");

    // The string values of the items, joined by a comma: the fixture describes a string as "string:" and its value.
    private static string Run(string expression) =>
        MapFixture
            .Run($"string-join(({expression}) ! string(.), ',')", XPathVersion.V40)
            .Replace("string:", string.Empty, System.StringComparison.Ordinal);
}
