namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Regex;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The flag <c>c</c> (comments) of the regular expression functions under XPath 4.0 (Functions and Operators 4.0, qt4cg/qtspecs
/// commit f0c99407): <c>#</c> opens a comment that ends at the next <c>#</c> or at the end of the pattern, except in a character
/// class or after a backslash. The flag is invalid under XPath 2.0, 3.0, and 3.1 (#3502).
/// </summary>
public class Xpath40CommentFlagTests
{
    [Test]
    [Arguments("matches('abc123', '#alpha#[a-zA-Z]{3#three#}[0-9]#numeric#{#three#3}', 'c')", "true")]
    [Arguments("matches('ac', 'a#b#c', 'c')", "true")]
    [Arguments("matches('abc', 'a#b#c', 'c')", "false")]
    [Arguments("matches('a', 'a# trailing comment', 'c')", "true")]
    [Arguments("matches('a#b', 'a\\#b', 'c')", "true")]
    [Arguments("matches('a#b', 'a[#]b', 'c')", "true")]
    [Arguments("matches('a b', 'a b#x#', 'cx')", "false")]
    [Arguments("matches('ab', 'a b#x#', 'cx')", "true")]
    [Arguments("matches('a#b', 'a#b', '')", "true")]
    [Arguments("matches('ab', 'a#b', '')", "false")]
    [Arguments("matches('a#b', 'a#b', 'q')", "true")]
    [Arguments("matches('a#b', 'a#b', 'cq')", "true")]
    public async Task Matches_WithC_SkipsTheComments(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("replace('02/17/2024', '(#month#..)/(#day#..)/(#year#....)', '$3-$1-$2', 'c')", "2024-02-17")]
    [Arguments(
        "replace('#02/#17/#2024', '\\#(#month#..)/\\#(#day#..)/\\#(#year#....)', '$3-$1-$2', 'c')",
        "2024-02-17"
    )]
    [Arguments("replace('02/17/2024', '(#month#..)/(#day#..)/(#year#....)# the end', '$3-$1-$2', 'c')", "2024-02-17")]
    [Arguments("replace('02/17/2024', '(#month#..)/(#day#..)/(#year##4 digits#....)', '$3-$1-$2', 'c')", "2024-02-17")]
    [Arguments("replace('banana', 'a#', '@', 'c')", "b@n@n@")]
    [Arguments("replace('ba(#)ana', 'a(#)a', '@', 'cq')", "b@na")]
    [Arguments("replace('banana', '( # make upper case # a )', 'A', 'cx')", "bAnAnA")]
    [Arguments("replace('banana', '( #[# a #]#)', 'A', 'cx')", "bAnAnA")]
    [Arguments("replace('ba#¢∞§¶nana', '[∞§¶#¢]', '', 'c')", "banana")]
    [Arguments("replace('ba#¢∞§¶nana', '[∞§\\]¶#¢]', '', 'c')", "banana")]
    [Arguments("replace('ba#na', '[\\#]', '')", "bana")]
    [Arguments("replace('#banana#', '\\#', '%')", "%banana%")]
    public async Task Replace_WithC_SkipsTheComments(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("tokenize('the long and short', '#whitespace# ', 'c')", "the|long|and|short")]
    [Arguments("tokenize('a#b', '#', '')", "a|b")]
    public async Task Tokenize_WithC_SkipsTheComments(string expression, string expected) =>
        await Assert.That(Run($"string-join({expression}, '|')")).IsEqualTo(expected);

    [Test]
    public async Task MatchingSegments_WithC_SkipsTheComments() =>
        await Assert
            .That(Run("fn:matching-segments(concat('Mary', char(13), 'Jones'), 'y#dot#.#dot#J', 'sc')?substring"))
            .IsEqualTo("y\rJ");

    [Test]
    [Arguments("matches('a', 'a', 'c')")]
    [Arguments("replace('a', 'a', 'b', 'c')")]
    [Arguments("tokenize('a', 'a', 'c')")]
    public async Task FlagC_BeforeXPath40_IsFORX0001(string expression)
    {
        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("FORX0001");
        }
    }

    [Test]
    public async Task EscapedHash_BeforeXPath40_IsFORX0002()
    {
        foreach (var version in new[] { XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code("replace('#banana#', '\\#', '%')", version)).IsEqualTo("FORX0002");
        }
    }

    [Test]
    public async Task Comments_BeforeXPath40_AreLiteralPatternText()
    {
        foreach (var version in new[] { XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert
                .That(MapFixture.Run("replace('banana', 'banana#123#', '%')", version))
                .IsEqualTo("string:banana");
        }
    }

    private static string Run(string expression) =>
        MapFixture
            .Run($"string-join(({expression}) ! string(.), ',')", XPathVersion.V40)
            .Replace("string:", string.Empty, System.StringComparison.Ordinal);
}
