namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Strings;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// XPath 4.0 accepts the code points of XML 1.1 in strings (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407): the control
/// characters U+0001 to U+0008, U+000B, U+000C, and U+000E to U+001F are permitted, U+0000 and the non-characters are not. XPath 3.1
/// and lower keep the characters of XML 1.0 (#3470).
/// </summary>
public class Xpath40ControlCharacterTests
{
    [Test]
    [Arguments("string-to-codepoints(codepoints-to-string(1))", "1")]
    [Arguments("string-to-codepoints(codepoints-to-string(8))", "8")]
    [Arguments("string-to-codepoints(codepoints-to-string(11))", "11")]
    [Arguments("string-to-codepoints(codepoints-to-string(12))", "12")]
    [Arguments("string-to-codepoints(codepoints-to-string(31))", "31")]
    [Arguments("string-to-codepoints(char(1))", "1")]
    [Arguments("string-to-codepoints(char(11))", "11")]
    [Arguments("string-to-codepoints(char('\\b'))", "8")]
    [Arguments("string-to-codepoints(char('\\f'))", "12")]
    [Arguments("char('\\b') eq char(8)", "true")]
    [Arguments("char('\\f') eq char(12)", "true")]
    public async Task ControlCharacter_IsPermittedInXPath40(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("codepoints-to-string(0)")]
    [Arguments("codepoints-to-string(55296)")]
    [Arguments("codepoints-to-string(65534)")]
    [Arguments("codepoints-to-string(65535)")]
    [Arguments("codepoints-to-string(1114112)")]
    [Arguments("char(0)")]
    [Arguments("char(65535)")]
    public async Task NonCharacter_IsStillFOCH0001InXPath40(string expression) =>
        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("FOCH0001");

    [Test]
    [Arguments("codepoints-to-string(1)")]
    [Arguments("codepoints-to-string(8)")]
    [Arguments("codepoints-to-string(11)")]
    [Arguments("codepoints-to-string(12)")]
    public async Task ControlCharacter_BeforeXPath40_IsFOCH0001(string expression)
    {
        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("FOCH0001");
        }
    }

    [Test]
    [Arguments("count(graphemes(codepoints-to-string((97, 1, 98))))", "3")]
    [Arguments("contains-token(codepoints-to-string((1, 32, 97)), 'a')", "true")]
    [Arguments("count(tokenize(codepoints-to-string((97, 1, 98)), codepoints-to-string(1)))", "2")]
    [Arguments("matches(codepoints-to-string(1), '^.$')", "true")]
    [Arguments(
        "matches(codepoints-to-string(8), '^[' || codepoints-to-string(1) || '-' || codepoints-to-string(8) || ']$')",
        "true"
    )]
    [Arguments("parse-json('\"\\u0001\"') ! string-to-codepoints(.)", "1")]
    [Arguments("normalize-space(codepoints-to-string((1, 32, 32, 2)))", "\u0001 \u0002")]
    public async Task ControlCharacter_IsHandledByTheStringFunctions(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("string-to-codepoints(string(xs:token(char(11) || 'a')))", "11,97")]
    [Arguments("string-to-codepoints(string(xs:normalizedString(char(11) || 'a')))", "11,97")]
    [Arguments("string-to-codepoints(string(xs:anyURI(char(11) || 'a')))", "11,97")]
    [Arguments("(char(11) || 'a') castable as xs:token", "true")]
    [Arguments("(char(11) || 'a') castable as xs:NMTOKEN", "false")]
    [Arguments("(char(11) || 'a') castable as xs:NCName", "false")]
    [Arguments("xs:untypedAtomic(char(11) || '1') castable as xs:integer", "false")]
    public async Task ControlCharacter_IsAValueOfTheStringTypesInXPath40(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("(codepoints-to-string(11) || 'a') castable as xs:token")]
    [Arguments("(codepoints-to-string(1) || 'a') castable as xs:normalizedString")]
    public async Task StringTypeCast_BeforeXPath40_IsFOCH0001(string expression)
    {
        foreach (var version in new[] { XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(MapFixture.Code(expression, version)).IsEqualTo("FOCH0001");
        }
    }

    // The string values of the items, joined by a comma: the fixture describes a string as "string:" and its value.
    private static string Run(string expression) =>
        MapFixture
            .Run($"string-join(({expression}) ! string(.), ',')", XPathVersion.V40)
            .Replace("string:", string.Empty, System.StringComparison.Ordinal);
}
