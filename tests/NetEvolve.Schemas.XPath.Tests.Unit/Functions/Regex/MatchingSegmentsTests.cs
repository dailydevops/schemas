namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Regex;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// <c>fn:matching-segments</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407, 2026-12-15): the matches of a pattern in an input, each as
/// a record of the substring, its 1-based position in code points, and the captured groups. It is visible in XPath 4.0 only.
/// </summary>
public class MatchingSegmentsTests
{
    private static string Eval(string query)
    {
        var compiled = MapFixture.TryCompile(query, out var diagnostic, XPathVersion.V40)
            ?? throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled.Evaluate(context));
    }

    [Test]
    [Arguments(2, true)]
    [Arguments(3, true)]
    [Arguments(0, false)]
    [Arguments(1, false)]
    [Arguments(4, false)]
    public async Task Registry_ResolvesTheArities_InXPath40Only(
        int arity,
        bool expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31, XPathVersion.V40 })
        {
            var resolved = Delta3Harness.TryResolve("matching-segments", arity, out _, version);
            await Assert.That(resolved).IsEqualTo(expected && version == XPathVersion.V40);
        }
    }

    [Test]
    public async Task Compile_InXPath31_ReturnsXpst0017_AndInXPath40Succeeds(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code("matching-segments('a', 'a')", XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(MapFixture.Code("matching-segments('a', 'a')", XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    // The empty input and the empty sequence are the empty string: a pattern that needs a character has no match in it, and one that does not need one matches once.
    [Arguments("count(matching-segments('', 'abc'))", "0")]
    [Arguments("count(matching-segments((), 'abc'))", "0")]
    [Arguments("matching-segments('', 'b?') ! ?position", "1")]
    [Arguments("matching-segments((), 'b?') ! ?position", "1")]
    [Arguments("matching-segments('', 'b?') ! ?substring", "")]
    [Arguments("matching-segments('', 'b?') ! map:size(?groups)", "0")]
    [Arguments("count(matching-segments('banana', 'custard'))", "0")]
    // The substrings and positions of the matches; the parts between the matches are not returned.
    [Arguments("matching-segments('banana', 'a') ! ?substring", "a|a|a")]
    [Arguments("matching-segments('banana', 'a') ! ?position", "2|4|6")]
    [Arguments("matching-segments('banana', '.+') ! ?position", "1")]
    [Arguments("matching-segments('banana', 'an') ! ?substring", "an|an")]
    [Arguments("matching-segments('banana', 'an') ! ?position", "2|4")]
    // A match without groups has an empty groups map.
    [Arguments("matching-segments('banana', 'a') ! map:size(?groups)", "0|0|0")]
    [Arguments("matching-segments('a', 'a')?groups instance of map(*)", "true")]
    // The fields of the record.
    [Arguments("map:keys(matching-segments('a', 'a'))", "substring|position|groups")]
    [Arguments("map:size(matching-segments('a', '(a)')?groups?1)", "4")]
    [Arguments("map:keys(matching-segments('a', '(a)')?groups?1)", "value|position|nr|name")]
    // The flags.
    [Arguments(
        "matching-segments('how now brown cow', '(HOW)|(NOW)|(BROWN)|(COW)', 'i') ! ?substring",
        "how|now|brown|cow"
    )]
    [Arguments(
        "matching-segments('how now brown cow', ' (HOW) | (NOW) | (BROWN) | (COW) ', 'ix') ! ?position",
        "1|5|9|15"
    )]
    [Arguments("matching-segments('how now brown cow', '(.*?ow\\s+)+', '') ! ?substring", "how now ")]
    [Arguments("matching-segments('how now', 'how', ()) ! ?substring", "how")]
    [Arguments("matching-segments('((banana))', '(banana)', 'q') ! ?position", "2")]
    [Arguments("count(matching-segments('((banana))', '(banana)', 'q')?groups?*)", "0")]
    // The flags s and m, and the dot that does not match a line feed.
    [Arguments("matching-segments(concat('a', char(10), 'b'), 'a.b') => count()", "0")]
    [Arguments("matching-segments(concat('a', char(10), 'b'), 'a.b', 's') ! ?position", "1")]
    [Arguments("matching-segments(string-join(('a','b','c'), char(10)), '^.$', 'm') ! ?position", "1|3|5")]
    [Arguments("matching-segments(concat('a', char(10), 'b'), '^.$') => count()", "0")]
    public async Task Segments_AreTheMatchesOfThePattern(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Eval(query)).IsEqualTo(expected);
    }

    [Test]
    // Groups are keyed by their number; a group that took no part in the match is absent.
    [Arguments("matching-segments('banana', 'a(n)') ! ?groups?1?value", "n|n")]
    [Arguments("matching-segments('banana', 'a(n)') ! ?groups?1?position", "3|5")]
    [Arguments("matching-segments('banana', 'a(n)') ! ?groups?1?nr", "1|1")]
    [Arguments("matching-segments('banana', 'a(n)') ! empty(?groups?1?name)", "true|true")]
    [Arguments("matching-segments('banana', '(a(n?))') ! ?groups?1?value", "an|an|a")]
    [Arguments("matching-segments('banana', '(a(n?))') ! ?groups?2?value", "n|n|")]
    [Arguments("matching-segments('banana', '(a(n?))') ! ?groups?2?position", "3|5|7")]
    [Arguments("matching-segments('how now brown cow', '(how)|(now)|(brown)|(cow)') ! map:keys(?groups)", "1|2|3|4")]
    [Arguments(
        "matching-segments('how now brown cow', '(how)|(now)|(brown)|(cow)') ! ?groups?*?value",
        "how|now|brown|cow"
    )]
    [Arguments("matching-segments('how now brown cow', '(how)|(now)|(brown)|(cow)') ! ?groups?*?position", "1|5|9|15")]
    // A group inside a loop reports its last iteration.
    [Arguments("matching-segments('how now brown cow', '(.*?ow\\s+)+')?groups?1?value", "now ")]
    [Arguments("matching-segments('how now brown cow', '(.*?ow\\s+)+')?groups?1?position", "5")]
    // A non-capturing group takes no number.
    [Arguments("matching-segments('banana', '(?:b(an)*a)')?substring", "banana")]
    [Arguments("matching-segments('banana', '(?:b(an)*a)')?groups?1?value", "an")]
    [Arguments("matching-segments('banana', '(?:b(an)*a)')?groups?1?position", "4")]
    // A group with an empty capture is present, positioned where it would start.
    [Arguments("matching-segments('banana', '(b)(x?)')?groups?2?value", "")]
    [Arguments("matching-segments('banana', '(b)(x?)')?groups?2?position", "2")]
    [Arguments("matching-segments('banana', '(b(x?))')?groups?2?position", "2")]
    [Arguments("matching-segments('a', '(a(b?))')?groups?2?position", "2")]
    [Arguments("matching-segments('a', '(a)(b?)')?groups?2?position", "2")]
    [Arguments("map:keys(matching-segments('banana', '(b)(x?)')?groups)", "1|2")]
    // A group that took no part is absent.
    [Arguments("map:keys(matching-segments('ab', '(a)|(b)')[2]?groups)", "2")]
    public async Task Groups_AreKeyedByTheirNumber(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Eval(query)).IsEqualTo(expected);
    }

    [Test]
    // The empty pattern is allowed and matches the zero-length string before each character and at the end: there is no FORX0003.
    [Arguments("matching-segments('abc', '') ! ?position", "1|2|3|4")]
    [Arguments("matching-segments('abc', '') ! ?substring", "|||")]
    [Arguments("count(matching-segments('abc', 'a|b|c?'))", "4")]
    [Arguments("matching-segments('abc', 'a|b|c?') ! ?substring", "a|b|c|")]
    [Arguments("count(matching-segments('', ''))", "1")]
    [Arguments("matching-segments('abc', 'x*') ! ?position", "1|2|3|4")]
    public async Task ZeroLengthMatches_AreSegmentsToo(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Eval(query)).IsEqualTo(expected);
    }

    [Test]
    // The positions count code points, not UTF-16 code units: U+1D11E is one code point.
    [Arguments("matching-segments(codepoints-to-string((119070, 97, 119070, 98)), 'a|(b)') ! ?position", "2|4")]
    [Arguments("matching-segments(codepoints-to-string((119070, 97, 119070, 98)), 'a|(b)')[2]?groups?1?position", "4")]
    [Arguments("matching-segments(codepoints-to-string((119070, 97)), 'a')?position", "2")]
    [Arguments("matching-segments(codepoints-to-string((119070, 97, 119070)), '')  ! ?position", "1|2|3|4")]
    [Arguments("matching-segments(codepoints-to-string((119070, 97, 98)), '(a)(b)')?groups?2?position", "3")]
    public async Task Positions_AreCodePoints(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Eval(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(
        "matching-segments(string-join(('Mary had a little lamb,', 'its fleece was black as soot,', 'it put its sooty foot.'), char(10)), '.+') ! ?position",
        "1|25|55"
    )]
    [Arguments(
        "matching-segments(string-join(('Mary had a little lamb,', 'its fleece was black as soot,', 'it put its sooty foot.'), char(10)), '^.+$', 'm') ! ?position",
        "1|25|55"
    )]
    public async Task Lines_AreSegmentsOfTheDotAndTheFlagM(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Eval(query)).IsEqualTo(expected);
    }

    [Test]
    // FORX0002: the pattern is invalid; FORX0001: the flags are invalid; the pattern is not tested when the input is empty only for FORX0003, which does not exist here.
    [Arguments("matching-segments('abc', ')-(')", "FORX0002")]
    [Arguments("matching-segments('', ')-(')", "FORX0002")]
    [Arguments("matching-segments('abc', 'abc', 'w')", "FORX0001")]
    [Arguments("matching-segments('abc', '(', 'w')", "FORX0001")]
    [Arguments("matching-segments(1, 'a')", "XPTY0004")]
    [Arguments("matching-segments(('a', 'b'), 'a')", "XPTY0004")]
    [Arguments("matching-segments('a', ('a', 'b'))", "XPTY0004")]
    [Arguments("matching-segments('a', 'a', ('i', 's'))", "XPTY0004")]
    [Arguments("matching-segments('a', ())", "XPTY0004")]
    public async Task Errors_FollowTheDraft(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    // The result type: each record is a map, and the records are the items of a sequence.
    [Arguments("matching-segments('a', 'a') instance of map(*)", "true")]
    [Arguments("matching-segments('aa', 'a') instance of map(*)+", "true")]
    [Arguments("matching-segments('a', 'b') instance of empty-sequence()", "true")]
    // The records are labeled: a match is an fn:matching-segment-record, and each captured group an fn:captured-group-record.
    [Arguments("matching-segments('banana', '(b)(x?)') instance of fn:matching-segment-record", "true")]
    [Arguments(
        "matching-segments('banana', '(b)(x?)')?groups instance of map(xs:integer, fn:captured-group-record)+",
        "true"
    )]
    [Arguments("matching-segments('banana', '(b)(x?)')?groups?1 instance of fn:captured-group-record", "true")]
    [Arguments("matching-segments('banana', '(b)(x?)')?groups?2 instance of fn:captured-group-record", "true")]
    [Arguments("matching-segments('banana', 'n') instance of fn:matching-segment-record+", "true")]
    [Arguments("matching-segments('a', '(a)')?groups instance of map(xs:integer, map(*))", "true")]
    // The named function reference and the keyword arguments.
    [Arguments("function-arity(matching-segments#2)", "2")]
    [Arguments("function-arity(matching-segments#3)", "3")]
    [Arguments("matching-segments(value := 'banana', pattern := 'an') ! ?position", "2|4")]
    [Arguments("matching-segments(pattern := 'A', value := 'banana', flags := 'i') ! ?position", "2|4|6")]
    public async Task Result_IsASequenceOfMaps(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Eval(query)).IsEqualTo(expected);
    }

    [Test]
    // The compiled regex record of fn:regex has the field, as a function item over the compiled pattern.
    [Arguments("regex('a(n)')?matching-segments('banana') ! ?position", "2|4")]
    [Arguments("regex('a(n)')?matching-segments('banana') ! ?groups?1?position", "3|5")]
    [Arguments("regex('A', 'i')?matching-segments('banana') ! ?position", "2|4|6")]
    [Arguments("count(regex('a')?matching-segments(''))", "0")]
    [Arguments("regex('a')?matching-segments instance of function(xs:string) as map(*)*", "true")]
    [Arguments("function-arity(regex('a')?matching-segments)", "1")]
    [Arguments(
        "let $r := regex('b') return deep-equal($r?matching-segments('abba'), matching-segments('abba', 'b'))",
        "true"
    )]
    public async Task RegexRecord_HasTheFieldMatchingSegments(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Eval(query)).IsEqualTo(expected);
    }
}
