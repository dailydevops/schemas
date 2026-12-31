namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.AnalyzeString;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The groups and the zero-length matches of <c>fn:analyze-string</c> under XPath 4.0 (Functions and Operators 4.0, qt4cg/qtspecs commit
/// f0c99407): a repeated group keeps the capture of each of its groups in input order, a group inside a lookahead is a
/// <c>lookahead-group</c> element without content, and a match of length zero is a <c>match</c> element, not FORX0003 (#3460). XPath 3.1
/// and lower keep FORX0003.
/// </summary>
public class Xpath40AnalyzeStringGroupTests
{
    private const string Open = "<analyze-string-result xmlns=\"http://www.w3.org/2005/xpath-functions\">";
    private const string Close = "</analyze-string-result>";

    [Test]
    // Plain groups, as the examples of the draft show them.
    [Arguments(
        "A1,C15,,D24, X50,",
        "([A-Z])([0-9]+)",
        "<match><group nr=\"1\">A</group><group nr=\"2\">1</group></match><non-match>,</non-match><match><group nr=\"1\">C</group><group nr=\"2\">15</group></match><non-match>,,</non-match><match><group nr=\"1\">D</group><group nr=\"2\">24</group></match><non-match>, </non-match><match><group nr=\"1\">X</group><group nr=\"2\">50</group></match><non-match>,</non-match>"
    )]
    // A group of an earlier iteration of a loop precedes the group of the last iteration.
    [Arguments("ab", "((a)|b)+", "<match><group nr=\"2\">a</group><group nr=\"1\">b</group></match>")]
    // An empty group nests in its enclosing group at the end, and is a sibling of a group that closed before it.
    [Arguments("a", "(a(b?))", "<match><group nr=\"1\">a<group nr=\"2\"/></group></match>")]
    [Arguments("a", "(a)(b?)", "<match><group nr=\"1\">a</group><group nr=\"2\"/></match>")]
    // A group of a lookahead is an element without content, with its text and its 1-based position as attributes.
    [Arguments(
        "abc",
        "(a)(?=(bc))(b)",
        "<match><group nr=\"1\">a</group><lookahead-group nr=\"2\" value=\"bc\" position=\"2\"/><group nr=\"3\">b</group></match><non-match>c</non-match>"
    )]
    [Arguments(
        "Chapter 5",
        "(Chapter|Appendix)(?=\\s+([0-9]+))",
        "<match><group nr=\"1\">Chapter</group><lookahead-group nr=\"2\" value=\"5\" position=\"9\"/></match><non-match> 5</non-match>"
    )]
    // The position counts code points.
    [Arguments(
        "\ud834\udd1eb",
        "(?=(b))",
        "<non-match>\ud834\udd1e</non-match><match><lookahead-group nr=\"1\" value=\"b\" position=\"2\"/></match><non-match>b</non-match>"
    )]
    public async Task Groups_FollowTheDraft(
        string input,
        string pattern,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Serialize($"analyze-string('{input}', '{pattern}')", XPathVersion.V40))
            .IsEqualTo(Open + expected + Close);
    }

    [Test]
    [Arguments(
        "There we go",
        "\\b(?=(\\w+))",
        "<match><lookahead-group nr=\"1\" value=\"There\" position=\"1\"/></match><non-match>There </non-match><match><lookahead-group nr=\"1\" value=\"we\" position=\"7\"/></match><non-match>we </non-match><match><lookahead-group nr=\"1\" value=\"go\" position=\"10\"/></match><non-match>go</non-match>"
    )]
    [Arguments(
        "abc",
        "x*",
        "<match/><non-match>a</non-match><match/><non-match>b</non-match><match/><non-match>c</non-match><match/>"
    )]
    [Arguments(
        "a b",
        "\\b",
        "<match/><non-match>a</non-match><match/><non-match> </non-match><match/><non-match>b</non-match><match/>"
    )]
    [Arguments("", "x*", "<match/>")]
    [Arguments("", "\\B", "<match/>")]
    [Arguments("", "a", null)]
    public async Task ZeroLengthMatch_IsAMatchElement_UnderXPath40(
        string input,
        string pattern,
        string? expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Serialize($"analyze-string('{input}', '{pattern}')", XPathVersion.V40))
            .IsEqualTo(expected is null ? Open[..^1] + "/>" : Open + expected + Close);
    }

    [Test]
    [Arguments("analyze-string('abc', 'x*')")]
    [Arguments("analyze-string('', 'x*')")]
    [Arguments("analyze-string('abc', 'b*', '')")]
    public async Task ZeroLengthMatch_UnderXPath31AndLower_IsFORX0003(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var version in new[] { XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("FORX0003");
        }
    }

    [Test]
    public async Task ARegexRecord_AnalyzeString_ReturnsAZeroLengthMatchUnderXPath40(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Serialize("regex('x*')?analyze-string('')", XPathVersion.V40))
            .IsEqualTo(Open + "<match/>" + Close);
    }

    private static string Serialize(string expression, XPathVersion version) =>
        MapFixture
            .Run($"serialize({expression}, map {{ 'method': 'xml', 'omit-xml-declaration': true() }})", version)
            .Replace("string:", string.Empty, StringComparison.Ordinal);
}
