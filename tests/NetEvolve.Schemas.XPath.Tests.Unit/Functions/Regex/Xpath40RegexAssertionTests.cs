namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Regex;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The zero-width assertions of the XPath 4.0 regular expression syntax (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407):
/// the word boundaries <c>\b</c> and <c>\B</c> and the lookahead and lookbehind assertions in both of their spellings. XPath 2.0, 3.0,
/// and 3.1 keep the dialect without them (#3354).
/// </summary>
public class Xpath40RegexAssertionTests
{
    private const string Clef = "codepoints-to-string(119070)";

    [Test]
    [Arguments("matches('ANY_URI_ZO', 'ANY_URI\\b')", "true")]
    [Arguments("matches('`XPST0005`', '\\bXPST0005\\b')", "false")]
    [Arguments("matches('a b', '\\bb\\b')", "true")]
    [Arguments("matches('ab', 'a\\b')", "false")]
    [Arguments("matches('ab', 'a\\Bb')", "true")]
    [Arguments("matches('a-', 'a\\b-')", "true")]
    [Arguments("matches('', '\\b')", "false")]
    [Arguments("matches('', '\\B')", "true")]
    [Arguments("matches(' ', '\\b')", "false")]
    [Arguments("matches('a', '^\\b')", "true")]
    [Arguments("matches('a', '\\b$')", "true")]
    [Arguments("matches('-', '^\\B')", "true")]
    [Arguments("matches('a_b', 'a\\b_')", "true")]
    [Arguments("matches(" + Clef + " || '-', '^.\\b')", "true")]
    [Arguments("matches(" + Clef + " || " + Clef + ", '^.\\B')", "true")]
    public async Task WordBoundary_Matches(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("replace('a nice cup of tea', '\\b', '|')", "|a| |nice| |cup| |of| |tea|")]
    [Arguments("replace('ab cd', '\\B', '-')", "a-b c-d")]
    [Arguments("string-join(tokenize('Do not eat', '\\b'), '|')", "Do| |not| |eat")]
    [Arguments("replace('a b', '\\b', function($k, $g) { '/' })", "/a/ /b/")]
    public async Task WordBoundary_ReplacesAndSplits(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("matches('Chapter 5', 'Chapter(?=\\s+[1-9])')", "true")]
    [Arguments("matches('Chapter x', 'Chapter(?=\\s+[1-9])')", "false")]
    [Arguments("matches('Chapter x', 'Chapter(?!\\s*[1-9])')", "true")]
    [Arguments("matches('Chapter 5', 'Chapter(?!\\s*[1-9])')", "false")]
    [Arguments("matches('ab', 'a(*positive_lookahead:b)')", "true")]
    [Arguments("matches('ac', 'a(*positive_lookahead:b)')", "false")]
    [Arguments("matches('ac', 'a(*negative_lookahead:b)')", "true")]
    [Arguments("matches('ab', 'a(*negative_lookahead:b)')", "false")]
    [Arguments("matches('a', 'a(?=)')", "true")]
    [Arguments("matches('ab', '(?=a)(?=ab)ab')", "true")]
    [Arguments("matches('ab', '(?=(?=a)a)ab')", "true")]
    [Arguments("matches('ab', '(?!(?=b))a')", "true")]
    [Arguments("matches('b', '^(?!(a))b\\1$')", "true")]
    [Arguments("matches('aab', '^(?=a*b)a+b$')", "true")]
    [Arguments("matches('A', '(?=a)A', 'i')", "true")]
    [Arguments("matches('ab', '(?=a|c)ab')", "true")]
    [Arguments("matches('a', '(?!)a')", "false")]
    public async Task Lookahead_Matches(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("replace('a nice cup of tea', '(?=\\W)', '|')", "a| nice| cup| of| tea")]
    [Arguments("replace('a nice cup of tea', '\\s(?=...(.))', ' $1')", "a enice  cup tof tea")]
    [Arguments("replace('abc', 'a(?=b)', 'X')", "Xbc")]
    [Arguments("replace('abac', 'a(?!b)', 'X')", "abXc")]
    [Arguments("replace('abc', '(?=(b))', '[$1]')", "a[b]bc")]
    [Arguments("replace('abc', '(?!(b))\\w', '[$1]')", "[]b[]")]
    [Arguments("replace('a1b2', '(?=\\d)', '#')", "a#1b#2")]
    [Arguments("string-join(tokenize('a,b,c', '(?=,)'), '|')", "a|,b|,c")]
    [Arguments("string-join(tokenize('a,b,c', '(?<=,)'), '|')", "a,|b,|c")]
    [Arguments("replace('abc', '(?=b)', function($k, $g) { '|' })", "a|bc")]
    [Arguments("replace('a nice', '\\s(?=(.))', function($k, $g) { '[' || $g?1 || ']' })", "a[n]nice")]
    public async Task Lookahead_ReplacesAndSplits(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("matches(" + Clef + " || 'b', '(?<=\\p{So})b')", "true")]
    [Arguments("matches(" + Clef + " || 'b', '(?<!\\p{So})b')", "false")]
    [Arguments("matches(" + Clef + " || 'b', concat('(?<=[^', " + Clef + ", '])b'))", "false")]
    [Arguments("matches(" + Clef + " || 'b', '(?<=.)b')", "true")]
    [Arguments("matches('ab', '(?<=a)b')", "true")]
    [Arguments("matches('cb', '(?<=a)b')", "false")]
    [Arguments("matches('b', '(?<=a)b')", "false")]
    [Arguments("matches('b', '(?<!a)b')", "true")]
    [Arguments("matches('ab', '(*positive_lookbehind:a)b')", "true")]
    [Arguments("matches('ab', '(*negative_lookbehind:a)b')", "false")]
    [Arguments("matches('xb', '(*negative_lookbehind:a)b')", "true")]
    [Arguments("matches('aXbYc', '(?<=a|bY)c')", "true")]
    [Arguments("matches('abYc', '(?<=a|bY)c')", "true")]
    [Arguments("matches('xYc', '(?<=a|bY)c')", "false")]
    [Arguments("matches('Ab', '(?<=a)b', 'i')", "true")]
    [Arguments("matches('a b', '(?<=\\s)b')", "true")]
    public async Task Lookbehind_Matches(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("replace('x[12] y[3]', '(?<=\\[)[0-9]+(?=\\])', '#')", "x[#] y[#]")]
    [Arguments("replace('$1 2 $3', '(?<!\\$)[0-9]+', '#')", "$1 # $3")]
    [Arguments("replace('aXbYc', '(?<=a|bY)c', 'Z')", "aXbYZ")]
    [Arguments("replace('ab', '(?<=a)', '-')", "a-b")]
    public async Task Lookbehind_Replaces(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("matches('a', '(?<=a+)b')")]
    [Arguments("matches('a', '(?<=a*)b')")]
    [Arguments("matches('a', '(?<=a?)b')")]
    [Arguments("matches('a', '(?<=a{2})b')")]
    [Arguments("matches('a', '(?<=(a))b')")]
    [Arguments("matches('a', '(?<=(?:a))b')")]
    [Arguments("matches('a', '(?<=^)b')")]
    [Arguments("matches('a', '(?<=\\b)b')")]
    [Arguments("matches('a', '(?<=(?=a))b')")]
    [Arguments("matches('a', '(?<=\\1)b')")]
    [Arguments("matches('a', '(?<=)b')")]
    [Arguments("matches('a', '(?<=a|)b')")]
    [Arguments("matches('a', '(?<!a+)b')")]
    [Arguments("matches('a', '(*positive_lookbehind:a+)b')")]
    public async Task Lookbehind_OfVariableLengthOrWithOtherConstructs_IsFORX0002(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("FORX0002");

    [Test]
    [Arguments("matches('a', '(?=a)*')")]
    [Arguments("matches('a', '(?=a)+')")]
    [Arguments("matches('a', '(?=a)?')")]
    [Arguments("matches('a', '(?!a){2}')")]
    [Arguments("matches('a', '(?<=a)*b')")]
    [Arguments("matches('a', '\\b*')")]
    [Arguments("matches('a', '\\B+')")]
    [Arguments("matches('a', '^*')")]
    [Arguments("matches('a', '$?')")]
    [Arguments("matches('a', '(*positive_lookahead:a)*')")]
    [Arguments("matches('a', '(?=a')")]
    [Arguments("matches('a', '(?<=a')")]
    [Arguments("matches('a', '(*positive_lookahead:a')")]
    [Arguments("matches('a', '(*unknown:a)')")]
    [Arguments("matches('a', '(*positive_lookahead a)')")]
    [Arguments("matches('a', '(*')")]
    [Arguments("matches('a', '(?<a')")]
    [Arguments("matches('a', '(?')")]
    [Arguments("matches('a', '(?i)a')")]
    [Arguments("matches('a', '[\\b]')")]
    public async Task Assertion_Misuse_IsFORX0002(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("FORX0002");

    [Test]
    [Arguments("matches('a', '\\ba')")]
    [Arguments("matches('a', '(?=a)')")]
    [Arguments("matches('a', '(?!a)')")]
    [Arguments("matches('a', '(?<=a)')")]
    [Arguments("matches('a', '(*positive_lookahead:a)')")]
    [Arguments("replace('a', '\\b', '-')")]
    [Arguments("tokenize('a', '(?=a)')")]
    public async Task Assertions_BeforeXPath40_AreFORX0002(string expression)
    {
        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("FORX0002");
        }
    }

    [Test]
    [Arguments("matches('a', '^*')")]
    [Arguments("matches('a', '$?')")]
    public async Task QuantifiedAnchor_BeforeXPath40_IsStillAccepted(string expression)
    {
        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code(expression, version)).IsEqualTo(string.Empty);
        }
    }

    [Test]
    [Arguments("matches('aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa', '(?=(a*)*c)')")]
    [Arguments("matches('aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa', '(?!(a|aa)+$)b')")]
    public async Task Assertions_RunUnderTheStepCeiling(string expression)
    {
        // The pattern backtracks without end; the shared step budget ends it with the engine code, or it finishes: it never hangs.
        var code = Code(expression);
        await Assert.That(code is "" or "XP0007").IsTrue();
    }

    [Test]
    [Arguments("matches($t, '\\bfoo\\b')", "false")]
    [Arguments("string-length(replace($t, '\\bfox\\b', 'x'))", "800000")]
    [Arguments("count(tokenize($t, '\\b'))", "400000")]
    public async Task WordBoundary_OnLongText_RunsOnTheLinearSimulation(string expression, string expected) =>
        await Assert
            .That(Run("let $t := string-join(for $i in 1 to 100000 return 'lorem fox ') return " + expression))
            .IsEqualTo(expected);

    [Test]
    public async Task Assertion_ErrorOfThePattern_ComesFromTheCallOfRegexToo()
    {
        await Assert.That(Code("regex('(?<=a+)b')")).IsEqualTo("FORX0002");
        await Assert.That(Run("regex('(?<=a)b')?matches('ab')")).IsEqualTo("true");
        await Assert.That(Run("matching-segments('ab', '(?=b)') ! ?position")).IsEqualTo("2");
    }

    private static string Run(string expression) =>
        MapFixture
            .Run($"string-join(({expression}) ! string(.), ',')", XPathVersion.V40)
            .Replace("string:", string.Empty, System.StringComparison.Ordinal);

    private static string Code(string expression) => MapFixture.Code(expression, XPathVersion.V40);
}
