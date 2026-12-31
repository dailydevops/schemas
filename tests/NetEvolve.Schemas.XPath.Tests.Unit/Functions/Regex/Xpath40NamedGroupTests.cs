namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Regex;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// Named capturing subexpressions under XPath 4.0 (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407): <c>(?&lt;name&gt;...)</c>,
/// the back-reference <c>\k&lt;name&gt;</c>, the replacement marker <c>$&lt;name&gt;</c>, and the group maps of
/// <c>fn:replace</c>, <c>fn:matching-segments</c>, and <c>fn:analyze-string</c>, where a named group is keyed by its name. Earlier versions
/// keep raising <c>FORX0002</c> and <c>FORX0004</c> (#3503).
/// </summary>
public class Xpath40NamedGroupTests
{
    [Test]
    [Arguments("matches('%true%', '^(?<delim>.).*\\k<delim>$')", "true")]
    [Arguments("matches('%true%ZZZ', '^(?<delim>.).*\\k<delim>$')", "false")]
    [Arguments("matches('abcabc', '(?<x>abc)\\k<x>')", "true")]
    [Arguments("matches('abcabd', '(?<x>abc)\\k<x>')", "false")]
    [Arguments("matches('aA', '(?<x>a)\\k<x>', 'i')", "true")]
    [Arguments("matches('a<x>', 'a(?<x>.*)x>', 'q')", "false")]
    public async Task Matches_NamedBackReference_ComparesTheCapturedText(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments(
        "replace('2026-07-17', '(?<year>....)-(?<month>..)-(?<day>..)', '$<day>/$<month>/$<year>')",
        "17/07/2026"
    )]
    [Arguments("replace('ab', '(?<x>a)|(?<y>b)', '[$<x>$<y>]')", "[a][b]")]
    [Arguments("replace('2026-06-25', '(?<year>\\d{4})-(?<month>\\d{2})-(?<day>\\d{2})', '$3/$2/$1')", "25/06/2026")]
    [Arguments("replace('a', '(?<x>a)', '\\$<x>')", "$<x>")]
    [Arguments("replace('a', 'a', '$<x>', 'q')", "$<x>")]
    [Arguments("replace('a nice', '\\s(?=(?<nx>.))', '[$<nx>]')", "a[n]nice")]
    [Arguments("replace('aba', '(?<n>a)?b\\k<n>', '[$<n>]')", "[a]")]
    [Arguments("replace('ab', '(?<n>a)|b', '[$<n>]')", "[a][]")]
    [Arguments("replace('a', '(?<x>a)', '$<x>$<x>$1')", "aaa")]
    public async Task Replace_NamedMarker_IsTheTextOfThatGroup(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("replace('a', '(?<x>a)', '$<x')")]
    [Arguments("replace('a', '(?<x>a)', '$<z>')")]
    [Arguments("replace('a', '(?<x>a)', '$<X>')")]
    [Arguments("replace('a', '(?<x>a)', '$<1x>')")]
    [Arguments("replace('a', '(?<x>a)', '$<>')")]
    [Arguments("replace('a', 'a', '$<x>')")]
    [Arguments("replace('b', 'a', '$<x')")]
    [Arguments("replace('a', '(?<x>a)', '$<')")]
    public async Task Replace_InvalidNamedMarker_IsFORX0004(string expression) =>
        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("FORX0004");

    [Test]
    [Arguments(
        "replace('17/7/2026', '(?<day>.+)/(?<month>.+)/(?<year>....)', fn($s, $g){$g -> `{?year}-{?month}-{?day}`})",
        "2026-7-17"
    )]
    [Arguments("replace('ab', '(?<x>a)(b)', fn($s, $g) { string-join(map:keys($g) ! string(.), '|') })", "x|2")]
    [Arguments(
        "replace('ab', '(?<x>a)|(?<y>b)', fn($s, $g) { '{' || string-join(map:keys($g) ! string(.), ',') || '}' })",
        "{x}{y}"
    )]
    [Arguments("replace('a', '(?<x>a)', fn($s, $g) { string(map:contains($g, 1)) })", "false")]
    [Arguments("replace('a', '(?<x>a)', fn($s, $g) { string(map:contains($g, 'x')) })", "true")]
    [Arguments(
        "replace('42 plus 7', '(?<first>\\d+) plus (?<second>\\d+)', fn($s, $g) { string($g?first + $g?second) })",
        "49"
    )]
    [Arguments("replace('a', '(a)', fn($s, $g) { string(map:contains($g, 1)) })", "true")]
    public async Task Replace_Function_GetsTheNamedGroupsByName(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("matching-segments('banana', 'a(?<letter>n)') ! map:keys(?groups)", "letter,letter")]
    [Arguments("matching-segments('banana', 'a(?<letter>n)') ! ?groups?letter?nr", "1,1")]
    [Arguments("matching-segments('banana', 'a(?<letter>n)') ! ?groups?letter?name", "letter,letter")]
    [Arguments("matching-segments('banana', 'a(?<letter>n)') ! ?groups?letter?position", "3,5")]
    [Arguments("matching-segments('banana', 'a(?<letter>n)') ! ?groups?letter?value", "n,n")]
    [Arguments(
        "map:keys(matching-segments('2026-06-25', '(?<year>\\d{4})-(?<month>\\d{2})-(?<day>\\d{2})')?groups)",
        "year,month,day"
    )]
    [Arguments(
        "matching-segments('2026-06-25', '(\\d{4})-(?<month>\\d{2})-(\\d{2})')?groups ! (map:keys(.) ! string(.))",
        "1,month,3"
    )]
    [Arguments(
        "string(map:contains(matching-segments('2026-06-25', '(\\d{4})-(?<month>\\d{2})-(\\d{2})')?groups, 2))",
        "false"
    )]
    [Arguments("matching-segments('2026-06-25', '(\\d{4})-(?<month>\\d{2})-(\\d{2})')?groups?month?nr", "2")]
    [Arguments("matching-segments('2026-06-25', '(\\d{4})-(?<month>\\d{2})-(\\d{2})')?groups?1?name => count()", "0")]
    [Arguments("matching-segments('how now', '(?<h>how)|(?<n>now)') ! (map:keys(?groups) ! string(.))", "h,n")]
    [Arguments(
        "matching-segments('Chapter 17', '(?<kind>Chapter|Appendix)\\s+(?=(?<num>\\d+))') ! (map:keys(?groups) ! string(.))",
        "kind,num"
    )]
    [Arguments(
        "matching-segments('Chapter 17', '(?<kind>Chapter|Appendix)\\s+(?=(?<num>\\d+))')?groups?num?value",
        "17"
    )]
    [Arguments(
        "matching-segments('2026-06-25', '(?<year>\\d{4})-(?<month>\\d{2})-(?<day>\\d{2})')/groups/*[?nr = 2]/value => string()",
        "06"
    )]
    public async Task MatchingSegments_NamedGroup_IsKeyedByItsName(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("analyze-string('how now brown cow', '(?<g1>brown)')//*:group ! (@nr || ':' || @name)", "1:g1")]
    [Arguments(
        "analyze-string('2026-06-25', '(?<y>\\d{4})-(?<m>\\d{2})-(?<d>\\d{2})')//*:group ! (@nr || ':' || @name)",
        "1:y,2:m,3:d"
    )]
    [Arguments("analyze-string('ab', '(a)(?<n>b)')//*:group ! (@nr || ':' || string(@name))", "1:,2:n")]
    [Arguments(
        "analyze-string('abcd', '.(?=(?<plusone>.))')//*:lookahead-group ! (@nr || ':' || @name || ':' || @value)",
        "1:plusone:b,1:plusone:c,1:plusone:d"
    )]
    [Arguments("string-join(analyze-string('how now', '(?<g1>how)|(?<g2>now)')//*:group ! @name, '+')", "g1+g2")]
    public async Task AnalyzeString_NamedGroup_HasTheNameAttribute(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("matches('a', '(?<x>a)')")]
    [Arguments("matches('a', '(?<x>a)\\k<x>')")]
    [Arguments("matches('a', '(a)\\k<x>')")]
    [Arguments("replace('a', '(?<x>a)', 'b')")]
    public async Task NamedGroups_BeforeXPath40_AreFORX0002(string expression)
    {
        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("FORX0002");
        }
    }

    [Test]
    [Arguments("replace('a', '(a)', '$<x>')")]
    [Arguments("replace('a', '(a)', '$<')")]
    public async Task NamedMarker_BeforeXPath40_IsFORX0004(string expression)
    {
        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("FORX0004");
        }
    }

    [Test]
    [Arguments("matches('a', '(?<>a)')")]
    [Arguments("matches('a', '(?<1a>a)')")]
    [Arguments("matches('a', '(?<a_b>a)')")]
    [Arguments("matches('a', '(?<\u03A3>.)')")]
    [Arguments("matches('a', '(?<x>a)(?<x>a)')")]
    [Arguments("matches('a', '(?<x>a)\\k<y>')")]
    [Arguments("matches('a', '(?<sigma>a)\\k<SIGMA>', 'i')")]
    [Arguments("matches('a', '(?<x>a)\\k<>')")]
    [Arguments("matches('a', '(?<x>a)\\k')")]
    [Arguments("matches('a', '(?<x>a)\\k<')")]
    public async Task InvalidNames_UnderXPath40_AreFORX0002(string expression) =>
        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("FORX0002");

    private static string Run(string expression) =>
        MapFixture
            .Run($"string-join(({expression}) ! string(.), ',')", XPathVersion.V40)
            .Replace("string:", string.Empty, System.StringComparison.Ordinal);
}
