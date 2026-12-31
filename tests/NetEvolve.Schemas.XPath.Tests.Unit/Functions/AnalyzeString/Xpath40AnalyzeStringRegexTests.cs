namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.AnalyzeString;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The XPath 4.0 regular expression syntax of <c>fn:analyze-string</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407): the
/// word boundaries <c>\b</c> and <c>\B</c>, the lookahead and lookbehind assertions, and the empty sequence for <c>$flags</c>. XPath 3.0
/// and 3.1 keep the dialect without them, and a pattern that matches the zero-length string stays FORX0003 in every version. The
/// segments are rendered as <c>kind:text</c> pairs.
/// </summary>
public class Xpath40AnalyzeStringRegexTests
{
    [Test]
    [Arguments("a nice cup", "\\bnice\\b", "non-match:a ,match:nice,non-match: cup")]
    [Arguments("ab", "a\\b", "non-match:ab")]
    [Arguments("ab", "a\\Bb", "match:ab")]
    [Arguments("ab cd", "\\B\\w\\b", "non-match:a,match:b,non-match: c,match:d")]
    public async Task WordBoundary_DividesTheInput(string input, string pattern, string expected) =>
        await Assert.That(Segments(input, pattern)).IsEqualTo(expected);

    [Test]
    [Arguments("abc", "a(?=b)", "match:a,non-match:bc")]
    [Arguments("abc", "a(?!b)", "non-match:abc")]
    [Arguments("abc", "(?<=a)b", "non-match:a,match:b,non-match:c")]
    [Arguments("abc", "(?<!a)b", "non-match:abc")]
    [Arguments("abc", "a(*positive_lookahead:b)", "match:a,non-match:bc")]
    [Arguments("abc", "(*positive_lookbehind:a)b", "non-match:a,match:b,non-match:c")]
    public async Task Lookaround_DividesTheInput(string input, string pattern, string expected) =>
        await Assert.That(Segments(input, pattern)).IsEqualTo(expected);

    [Test]
    public async Task Lookahead_RespectsTheFlags()
    {
        await Assert.That(Segments("A", "(?=a)A")).IsEqualTo("non-match:A");
        await Assert.That(Segments("A", "(?=a)A", "i")).IsEqualTo("match:A");
    }

    [Test]
    public async Task Lookahead_GroupCapturingOutsideTheMatch_IsOmitted()
    {
        // The match element cannot hold text that lies outside the match, so the group is left out and the segments stay intact.
        await Assert.That(Run("count(analyze-string('ab', 'a(?=(b))')//fn:group)", XPathVersion.V40)).IsEqualTo("0");
        await Assert.That(Segments("ab", "a(?=(b))")).IsEqualTo("match:a,non-match:b");
    }

    [Test]
    [Arguments("analyze-string('a', 'a', ())/fn:match/string()")]
    [Arguments("analyze-string('a', 'a', flags := ())/fn:match/string()")]
    public async Task EmptySequence_IsAcceptedForTheFlags(string expression) =>
        await Assert.That(Run(expression, XPathVersion.V40)).IsEqualTo("a");

    [Test]
    public async Task EmptySequence_ForTheFlags_BeforeXPath40_IsATypeError()
    {
        foreach (var version in new[] { XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code("analyze-string('a', 'a', ())", version)).IsEqualTo("XPTY0004");
        }
    }

    [Test]
    [Arguments("analyze-string('ab', '\\bb')")]
    [Arguments("analyze-string('ab', 'a(?=b)')")]
    [Arguments("analyze-string('ab', '(?<=a)b')")]
    public async Task Assertions_BeforeXPath40_AreFORX0002(string expression)
    {
        foreach (var version in new[] { XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("FORX0002");
        }
    }

    [Test]
    [Arguments("analyze-string('a b', '\\b')")]
    [Arguments("analyze-string('ab', '(?=a)')")]
    [Arguments("analyze-string('', '\\B')")]
    public async Task ZeroLengthMatch_IsFORX0003_AlsoUnderXPath40(string expression) =>
        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("FORX0003");

    [Test]
    public async Task RegexRecord_AnalyzeString_FollowsTheXPath40Syntax() =>
        await Assert
            .That(Run("regex('(?<=a)b')?analyze-string('abc')/fn:match/string()", XPathVersion.V40))
            .IsEqualTo("b");

    private static string Segments(string input, string pattern, string flags = "") =>
        Run($"analyze-string('{input}', '{pattern}', '{flags}')/*!(local-name() || ':' || string())", XPathVersion.V40);

    private static string Run(string expression, XPathVersion version) =>
        MapFixture
            .Run($"string-join(({expression}) ! string(.), ',')", version)
            .Replace("string:", string.Empty, StringComparison.Ordinal);
}
