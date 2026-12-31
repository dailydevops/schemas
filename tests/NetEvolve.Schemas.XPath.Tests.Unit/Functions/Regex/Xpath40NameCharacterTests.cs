namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Regex;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The name characters of XPath 4.0 are those of the fifth edition of XML 1.0 (Functions and Operators 4.0, qt4cg/qtspecs commit
/// f0c99407): the cast to the name types and the escapes <c>\i</c> and <c>\c</c> accept U+2F00 to U+2FEF (Kangxi radicals), which
/// the older rules reject. XPath 3.1 and lower keep the older rules (#3515).
/// </summary>
public class Xpath40NameCharacterTests
{
    [Test]
    [Arguments("codepoints-to-string(12032) castable as xs:NCName", "true")]
    [Arguments("codepoints-to-string(12271) castable as xs:NCName", "true")]
    [Arguments("codepoints-to-string(12272) castable as xs:NCName", "false")]
    [Arguments("codepoints-to-string(11263) castable as xs:NCName", "false")]
    [Arguments("codepoints-to-string(11264) castable as xs:NCName", "true")]
    [Arguments("codepoints-to-string(12289) castable as xs:NCName", "true")]
    [Arguments("codepoints-to-string(12032) castable as xs:Name", "true")]
    [Arguments("codepoints-to-string(12032) castable as xs:NMTOKEN", "true")]
    [Arguments("codepoints-to-string(12032) castable as xs:ID", "true")]
    [Arguments("'a b' castable as xs:NCName", "false")]
    [Arguments("'1a' castable as xs:NCName", "false")]
    [Arguments("xs:NCName(codepoints-to-string(12032)) instance of xs:NCName", "true")]
    public async Task Cast_UsesTheFifthEditionInXPath40(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("matches(codepoints-to-string((12032, 12032)), '^\\i\\c$')", "true")]
    [Arguments("matches(codepoints-to-string((12271, 12271)), '^\\i\\c$')", "true")]
    [Arguments("matches(codepoints-to-string((12272, 12272)), '^\\i\\c$')", "false")]
    [Arguments("matches(codepoints-to-string(12032), '^\\I$')", "false")]
    public async Task RegexEscapes_UseTheFifthEditionInXPath40(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("codepoints-to-string(12032) castable as xs:NCName")]
    [Arguments("codepoints-to-string(12032) castable as xs:Name")]
    [Arguments("matches(codepoints-to-string((12032, 12032)), '^\\i\\c$')")]
    public async Task CastAndEscapes_BeforeXPath40_KeepTheOlderRules(string expression)
    {
        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(RunIn(expression, version)).IsEqualTo("false");
        }
    }

    // The string values of the items, joined by a comma: the fixture describes a string as "string:" and its value.
    private static string Run(string expression) =>
        MapFixture
            .Run($"string-join(({expression}) ! string(.), ',')", XPathVersion.V40)
            .Replace("string:", string.Empty, System.StringComparison.Ordinal);

    private static string RunIn(string expression, XPathVersion version) =>
        MapFixture
            .Run($"string(({expression}))", version)
            .Replace("string:", string.Empty, System.StringComparison.Ordinal);
}
