namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Regex;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The range forms of character classes in XPath 4.0 regular expressions (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407),
/// which follow XSD 1.1: a hyphen between the members of a class is a literal member. XPath 3.1 and lower reject these forms with
/// FORX0002 (#3501).
/// </summary>
public class Xpath40RegexCharacterClassTests
{
    [Test]
    [Arguments("matches('5', '^[0-9-.]$')", "true")]
    [Arguments("matches('-', '^[0-9-.]$')", "true")]
    [Arguments("matches('.', '^[0-9-.]$')", "true")]
    [Arguments("matches('a', '^[0-9-.]$')", "false")]
    [Arguments("matches('input', '[0-9-.]*/')", "false")]
    [Arguments("matches('b', '^[^a-d-b-c]$')", "false")]
    [Arguments("matches('-', '^[^a-d-b-c]$')", "false")]
    [Arguments("matches('e', '^[^a-d-b-c]$')", "true")]
    [Arguments("matches('-', '^[a-a-x-x]$')", "true")]
    [Arguments("matches('x', '^[a-a-x-x]$')", "true")]
    [Arguments("matches('b', '^[a-a-x-x]$')", "false")]
    [Arguments("matches('a-1x-7', '^[a-c-1-4x-z-7-9]*$')", "true")]
    [Arguments("matches('a-1z6', '^[a-c-1-4x-z-7-9]*$')", "false")]
    [Arguments("matches('-', '^[a-z--]$')", "true")]
    [Arguments("matches('m', '^[a-z--]$')", "true")]
    public async Task HyphenBetweenMembers_IsALiteralMember(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("matches('-', '^[a-z-]$')", "true")]
    [Arguments("matches('-', '^[-a-z]$')", "true")]
    [Arguments("matches('m', '^[a-z-[m]]$')", "false")]
    [Arguments("matches('q', '^[a-z-[m]]$')", "true")]
    public async Task ExistingForms_AreUnchangedInXPath40(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("matches('a', '[--z]')")]
    [Arguments("matches('a', '[z-a]')")]
    [Arguments("matches('a', '[a--z]')")]
    public async Task InvalidRanges_AreStillFORX0002InXPath40(string expression) =>
        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("FORX0002");

    [Test]
    [Arguments("matches('a', '[0-9-.]')")]
    [Arguments("matches('a', '[^a-d-b-c]')")]
    [Arguments("matches('a', '[a-a-x-x]')")]
    public async Task HyphenBetweenMembers_BeforeXPath40_IsFORX0002(string expression)
    {
        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("FORX0002");
        }
    }

    // The string values of the items, joined by a comma: the fixture describes a string as "string:" and its value.
    private static string Run(string expression) =>
        MapFixture
            .Run($"string-join(({expression}) ! string(.), ',')", XPathVersion.V40)
            .Replace("string:", string.Empty, System.StringComparison.Ordinal);
}
