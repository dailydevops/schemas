namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Json;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

/// <summary>
/// The XPath 4.0 rules of <c>fn:xml-to-json</c>: an empty option argument, the <c>escape-solidus</c> option, the numbers that keep their
/// lexical form, and the keys that are compared after their escape sequences are resolved. XPath 3.1 keeps its rules.
/// </summary>
public class XmlToJsonOptions40Tests
{
    private const string Fn = "http://www.w3.org/2005/xpath-functions";

    private static string Number(string text, XPathVersion version) =>
        DocumentsHarness.Run($"xml-to-json(parse-xml(\"<number xmlns='{Fn}'>{text}</number>\"))", version: version);

    private static string Json(string xml, string options, XPathVersion version) =>
        DocumentsHarness.Run(
            $"xml-to-json(parse-xml(\"{xml.Replace("\"", "'", System.StringComparison.Ordinal)}\"){options})",
            version: version
        );

    [Test]
    [Arguments("1234567890.01234567890", "1234567890.01234567890")]
    [Arguments("1.234e10", "1.234e10")]
    [Arguments(" 10000000 ", "10000000")]
    [Arguments("-001.15e01", "-1.15e01")]
    [Arguments("00.01E02", "0.01E02")]
    [Arguments(".01E02", "0.01E02")]
    [Arguments("+1.e+02", "1.0e+02")]
    [Arguments("+1.E+02", "1.0E+02")]
    [Arguments("10.", "10.0")]
    [Arguments("-0e0", "-0e0")]
    [Arguments("23.0", "23.0")]
    [Arguments("-1E-6", "-1E-6")]
    public async Task V40_Numbers_KeepTheirLexicalFormExceptForTheRulesOfJson(string input, string expected) =>
        await Assert.That(Number(input, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("NaN")]
    [Arguments("INF")]
    [Arguments("1e")]
    [Arguments("abc")]
    [Arguments("")]
    public async Task V40_ANumberThatIsNoDouble_RaisesFOJS0006(string input) =>
        await Assert.That(Number(input, XPathVersion.V40)).IsEqualTo("error:FOJS0006");

    [Test]
    public async Task V31_Numbers_AreFormattedAsDoubles()
    {
        await Assert.That(Number("1234567890.01234567890", XPathVersion.V31)).IsEqualTo("1.2345678900123458E9");
        await Assert.That(Number("1.234e10", XPathVersion.V31)).IsEqualTo("1.234E10");
    }

    [Test]
    public async Task V40_EmptyOptions_UseTheDefaults() =>
        await Assert.That(Json($"<string xmlns='{Fn}'>a/b</string>", ", ()", XPathVersion.V40)).IsEqualTo("\"a\\/b\"");

    [Test]
    public async Task V40_EscapeSolidus_DecidesWhetherTheSolidusIsEscaped()
    {
        var xml = $"<string xmlns='{Fn}'>a/b</string>";

        await Assert.That(Json(xml, ", map { 'escape-solidus': false() }", XPathVersion.V40)).IsEqualTo("\"a/b\"");
        await Assert.That(Json(xml, ", map { 'escape-solidus': true() }", XPathVersion.V40)).IsEqualTo("\"a\\/b\"");
        await Assert.That(Json(xml, ", {}", XPathVersion.V40)).IsEqualTo("\"a\\/b\"");
        await Assert.That(Json(xml, ", map { 'escape-solidus': 'no' }", XPathVersion.V40)).IsEqualTo("error:XPTY0004");
        await Assert
            .That(
                Json(
                    $"<string xmlns='{Fn}' escaped='true'>a/b \\/</string>",
                    ", map { 'escape-solidus': false() }",
                    XPathVersion.V40
                )
            )
            .IsEqualTo("\"a/b \\/\"");
        await Assert
            .That(
                Json(
                    $"<map xmlns='{Fn}'><string key='1/2'>0.5</string></map>",
                    ", map { 'escape-solidus': false() }",
                    XPathVersion.V40
                )
            )
            .IsEqualTo("{\"1/2\":\"0.5\"}");
        await Assert.That(Json(xml, ", map { 'escape-solidus': false() }", XPathVersion.V31)).IsEqualTo("\"a\\/b\"");
    }

    [Test]
    [Arguments("a", "\\u0061")]
    [Arguments("\\n", "\\u000A")]
    public async Task V40_KeysAreComparedAfterTheirEscapeSequencesAreResolved(string first, string second)
    {
        var xml =
            $"<map xmlns='{Fn}'><null key='{first}' escaped-key='true'/><null key='{second}' escaped-key='true'/></map>";

        await Assert.That(Json(xml, string.Empty, XPathVersion.V40)).IsEqualTo("error:FOJS0006");
    }

    [Test]
    public async Task V40_IndentStaysAnOption() =>
        await Assert
            .That(
                Json($"<array xmlns='{Fn}'><number>1</number></array>", ", map { 'indent': true() }", XPathVersion.V40)
            )
            .Contains("1");

    [Test]
    [Arguments("1.2.3")]
    [Arguments("+")]
    [Arguments(".")]
    [Arguments("1e+")]
    [Arguments("1 2")]
    [Arguments("0x10")]
    public async Task V40_MalformedNumbers_RaiseFOJS0006(string input) =>
        await Assert.That(Number(input, XPathVersion.V40)).IsEqualTo("error:FOJS0006");

    [Test]
    [Arguments("+.5", "0.5")]
    [Arguments("-.5e3", "-0.5e3")]
    [Arguments("000", "0")]
    [Arguments("5", "5")]
    public async Task V40_NumbersWithoutADigitBesideThePoint_GetOne(string input, string expected) =>
        await Assert.That(Number(input, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("\\b", "\\u0008")]
    [Arguments("\\f", "\\u000C")]
    [Arguments("\\r", "\\u000d")]
    [Arguments("\\t", "\\u0009")]
    [Arguments("\\/", "/")]
    [Arguments("\\\\", "\\u005C")]
    public async Task V40_KeysWithEveryKindOfEscapeSequence_AreDuplicatesOfTheirResolvedForm(
        string first,
        string second
    )
    {
        var xml =
            $"<map xmlns='{Fn}'><null key='{first}' escaped-key='true'/><null key='{second}' escaped-key='true'/></map>";

        await Assert.That(Json(xml, string.Empty, XPathVersion.V40)).IsEqualTo("error:FOJS0006");
    }

    [Test]
    public async Task V40_Indent_WritesNestedValuesOnSeparateLines()
    {
        var xml =
            $"<map xmlns='{Fn}'><array key='a'><number>1.0</number><string>x</string></array><map key='b'/></map>";

        await Assert.That(Json(xml, ", map { 'indent': true() }", XPathVersion.V40)).Contains("\n");
    }

    [Test]
    [Arguments(", map { 'outdent': true() }")]
    [Arguments(", map { 'indent': false(), 'outdent': true() }")]
    [Arguments(", map { 1: true() }")]
    public async Task V40_AnUnknownOption_RaisesXPTY0004(string options) =>
        await Assert
            .That(Json($"<string xmlns='{Fn}'>a</string>", options, XPathVersion.V40))
            .IsEqualTo("error:XPTY0004");

    [Test]
    public async Task V40_AnOptionInANamespace_IsIgnored() =>
        await Assert
            .That(
                Json($"<string xmlns='{Fn}'>a</string>", ", map { QName('urn:x', 'p:opt'): true() }", XPathVersion.V40)
            )
            .IsEqualTo("\"a\"");

    [Test]
    public async Task V31_AnUnknownOption_IsIgnored() =>
        await Assert
            .That(Json($"<string xmlns='{Fn}'>a</string>", ", map { 'outdent': true() }", XPathVersion.V31))
            .IsEqualTo("\"a\"");

    [Test]
    [Arguments("&#xA0;1")]
    [Arguments("1&#xA0;")]
    [Arguments("&#x2003;1")]
    [Arguments("&#x85;1")]
    public async Task V40_ANumberWithWhiteSpaceThatIsNotXmlWhiteSpace_RaisesFOJS0006(string input) =>
        await Assert.That(Number(input, XPathVersion.V40)).IsEqualTo("error:FOJS0006");

    [Test]
    [Arguments("&#xA0;true")]
    [Arguments("false&#xA0;")]
    [Arguments("&#x2003;true")]
    public async Task V40_ABooleanWithWhiteSpaceThatIsNotXmlWhiteSpace_RaisesFOJS0006(string input) =>
        await Assert
            .That(Json($"<boolean xmlns='{Fn}'>{input}</boolean>", string.Empty, XPathVersion.V40))
            .IsEqualTo("error:FOJS0006");

    [Test]
    public async Task V40_XmlWhiteSpaceAroundANumberOrBoolean_IsStripped()
    {
        await Assert.That(Number(" &#9;&#10;&#13;1 ", XPathVersion.V40)).IsEqualTo("1");
        await Assert
            .That(Json($"<boolean xmlns='{Fn}'> &#9;&#10;&#13;true </boolean>", string.Empty, XPathVersion.V40))
            .IsEqualTo("true");
    }

    [Test]
    public async Task V31_WhiteSpaceThatIsNotXmlWhiteSpace_IsStillStripped()
    {
        await Assert.That(Number("&#xA0;1", XPathVersion.V31)).IsEqualTo("1");
        await Assert
            .That(Json($"<boolean xmlns='{Fn}'>&#xA0;true</boolean>", string.Empty, XPathVersion.V31))
            .IsEqualTo("true");
    }
}
