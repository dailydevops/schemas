namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Regex;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The Script property in the category escapes of the regular expression functions under XPath 4.0 (Functions and Operators 4.0,
/// qt4cg/qtspecs commit f0c99407): <c>\p{Script=Greek}</c> and <c>\P{Script=Grek}</c> with the long names, the short names, and the
/// other aliases of Unicode, in and outside character classes. Earlier versions keep raising <c>FORX0002</c> (#3504).
/// </summary>
public class Xpath40ScriptPropertyTests
{
    [Test]
    [Arguments("matches('\u1F00', '\\p{Script=Greek}')", "true")]
    [Arguments("matches('\u1F00', '\\p{IsGreek}')", "false")]
    [Arguments("matches('\u1F00', '\\p{Script=Grek}')", "true")]
    [Arguments("matches('\u1F00', '\\P{Script=Greek}')", "false")]
    [Arguments("matches('a', '\\P{Script=Greek}')", "true")]
    [Arguments("matches('a\u03B1\u1F00', '^[\\p{Script=Greek}a]+$')", "true")]
    [Arguments("matches('b\u03B1', '^[\\p{Script=Greek}a]+$')", "false")]
    [Arguments("matches('\u03B1', '^[^\\p{Script=Latn}]$')", "true")]
    [Arguments("matches('\U00010300', '^\\p{Script=Old_Italic}$')", "true")]
    [Arguments("matches('\U0001D800', '^\\p{Script=SignWriting}$')", "true")]
    [Arguments("matches('\u2C80', '^\\p{Script=Qaac}$')", "true")]
    [Arguments("matches('\u2C80', '^\\p{Script=Coptic}$')", "true")]
    [Arguments("matches('\u30A2', '\\p{Script=Katakana_Or_Hiragana}')", "false")]
    [Arguments("matches('\u30A2', '^[^\\p{Script=Hrkt}]$')", "true")]
    [Arguments("matches('\u30A2', '\\p{Script=Katakana}')", "true")]
    [Arguments("matches('A', '\\p{Script=Latin}\\p{Lu}*')", "true")]
    [Arguments("matches('1', '\\p{Script=Common}')", "true")]
    [Arguments("matches('\u0301', '\\p{Script=Inherited}')", "true")]
    [Arguments("matches('\u0378', '\\p{Script=Unknown}')", "true")]
    [Arguments("matches('A', '\\p{Script=Unknown}')", "false")]
    [Arguments("matches('A', '\\p{Script=Latin}', 'i')", "true")]
    [Arguments("matches('\u03B1', '\\p{Script=Latin}', 'i')", "false")]
    public async Task Matches_ScriptProperty_FollowsTheScriptOfTheCharacter(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("replace('a\u03B1b\u03B2', '\\p{Script=Greek}', '-')", "a-b-")]
    [Arguments("string-join(tokenize('ab\u03B1cd', '\\p{Script=Greek}'), '|')", "ab|cd")]
    public async Task ReplaceAndTokenize_ScriptProperty_FollowTheScriptOfTheCharacter(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("matches('a', '\\p{Script=BadScriptName}')")]
    [Arguments("matches('a', '\\p{Script=greek}')")]
    [Arguments("matches('a', '\\p{Script=}')")]
    [Arguments("matches('a', '\\p{script=Greek}')")]
    [Arguments("matches('a', '\\p{ Script=Greek}')")]
    [Arguments("matches('a', '\\p{Script=Greek }')")]
    [Arguments("matches('a', '[\\p{Script=Nope}]')")]
    public async Task ScriptProperty_WithAnUnknownName_IsFORX0002(string expression) =>
        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("FORX0002");

    [Test]
    [Arguments("matches('a', '\\p{Script=Latin}')")]
    [Arguments("matches('a', '\\P{Script=Greek}')")]
    [Arguments("matches('a', '[\\p{Script=Greek}a]')")]
    public async Task ScriptProperty_BeforeXPath40_IsFORX0002(string expression)
    {
        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("FORX0002");
        }
    }

    private static string Run(string expression) =>
        MapFixture
            .Run($"string-join(({expression}) ! string(.), ',')", XPathVersion.V40)
            .Replace("string:", string.Empty, System.StringComparison.Ordinal);
}
