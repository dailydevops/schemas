namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Json;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

/// <summary>
/// The XPath 4.0 rules of <c>fn:json-to-xml</c> and <c>fn:parse-json</c> for the byte order mark, <c>fn:json-to-xml</c> for numbers
/// in their lexical form, the reworked <c>escape</c> option, and the fallback function.
/// XPath 3.1 keeps its rules for fn:parse-json.
/// </summary>
public class JsonToXmlOptions40Tests
{
    private static string V40(string expression) => DocumentsHarness.Run(expression, version: XPathVersion.V40);

    private static string V31(string expression) => DocumentsHarness.Run(expression, version: XPathVersion.V31);

    [Test]
    [Arguments("23E0", "23E0")]
    [Arguments("0.23e+02", "0.23e+02")]
    [Arguments("-0", "-0")]
    [Arguments("1.50", "1.50")]
    public async Task V40_Numbers_KeepTheirLexicalForm(string json, string expected)
    {
        await Assert.That(V40($"json-to-xml('{json}')/*/string()")).IsEqualTo(expected);
        await Assert.That(V40($"json-to-xml('{json}', ())/*/string()")).IsEqualTo(expected);
        await Assert.That(V40($"json-to-xml('{json}', map {{}})/*/string()")).IsEqualTo(expected);
    }

    [Test]
    public async Task V31_Numbers_KeepTheirLexicalForm() =>
        await Assert.That(V31("json-to-xml('23E0')/*/string()")).IsEqualTo("23E0");

    [Test]
    public async Task V40_NumberParser_IsNotDefinedAndATypeError()
    {
        await Assert
            .That(V40("json-to-xml('[1, 2.5]', map { 'number-parser': function($n) { xs:decimal($n) * 2 } })"))
            .IsEqualTo("error:XPTY0004");
        await Assert.That(V40("json-to-xml('[1]', map { 'number-parser': () })")).IsEqualTo("error:XPTY0004");
        await Assert.That(V40("json-to-xml('[1]', map { 'number-parser': 1 })")).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task V40_AByteOrderMark_IsSkipped()
    {
        await Assert.That(V40("json-to-xml(codepoints-to-string(65279) || '[1]')/*/*/string()")).IsEqualTo("1");
        await Assert
            .That(
                V40(
                    "parse-json(codepoints-to-string(65279) || '[1]') => Q{http://www.w3.org/2005/xpath-functions/array}size()"
                )
            )
            .IsEqualTo("1");
        await Assert.That(V31("json-to-xml(codepoints-to-string(65279) || '[1]')/*/*/string()")).IsEqualTo("1");
        await Assert.That(V31("parse-json(codepoints-to-string(65279) || '[1]')")).IsEqualTo("error:FOJS0001");
    }

    [Test]
    public async Task V40_Escape_RepresentsTheSpecialCharactersInEscapedForm()
    {
        const string input =
            "'{\"a\":\"\\u000C\", \"\\u0007\":\"bell\", \"b\\\\\":\"\\\\\", \"%\":\"\\u0025\"}', map { 'escape': true() }";

        await Assert.That(V40($"json-to-xml({input})/*/*:string[@key = 'a']/string()")).IsEqualTo("\\f");
        await Assert.That(V40($"json-to-xml({input})/*/*:string[. = 'bell']/@key/string()")).IsEqualTo("\\u0007");
        await Assert.That(V40($"json-to-xml({input})/*/*:string[. = 'bell']/@escaped-key/string()")).IsEqualTo("true");
        await Assert.That(V40($"json-to-xml({input})/*/*:string[@key = 'a']/@escaped/string()")).IsEqualTo("true");
        await Assert.That(V40($"json-to-xml({input})/*/*:string[@key = 'b\\\\']/string()")).IsEqualTo("\\\\");
        await Assert.That(V40($"json-to-xml({input})/*/*:string[@key = '%']/string()")).IsEqualTo("%");
        await Assert
            .That(V40("json-to-xml('\"\\\\\\/\\\"\\r\\t\\u0020\"', map { 'escape': true() })/*/string()"))
            .IsEqualTo("\\\\/\"\\r\\t ");
        await Assert.That(V31("json-to-xml('\"\\u0025\"', map { 'escape': true() })/*/string()")).IsEqualTo("%");
    }

    [Test]
    public async Task V40_EscapeFalse_KeepsThePermittedControlCharacters()
    {
        const string input = "'{\"a\":\"\\u000C\", \"\\u0007\":\"bell\"}', map { 'escape': false() }";

        await Assert.That(V40($"json-to-xml({input})/*/*:string[@key = 'a']/string-to-codepoints(.)")).IsEqualTo("12");
        await Assert
            .That(V40($"json-to-xml({input})/*/*:string[. = 'bell']/@key/string-to-codepoints(.)"))
            .IsEqualTo("7");
    }

    [Test]
    public async Task V40_EscapeFalseWithFallback_KeepsThePermittedControlCharacters()
    {
        const string input =
            "'{\"a\":\"\\u000C\", \"\\u0007\":\"bell\"}', map { 'escape': false(), 'fallback': function($s) { '??' } }";

        await Assert.That(V40($"json-to-xml({input})/*/*:string[@key = 'a']/string-to-codepoints(.)")).IsEqualTo("12");
        await Assert
            .That(V40($"json-to-xml({input})/*/*:string[. = 'bell']/@key/string-to-codepoints(.)"))
            .IsEqualTo("7");
    }

    [Test]
    public async Task V40_EscapeFalse_KeepsLineSeparatorsOfXml11AsTheyAreWritten()
    {
        const string input = "'[\"\\u000C\\u0085\\u2028\\u0007\"]', map { 'escape': false() }";
        const string plain = "'[\"\\u0085\\u2028\"]', map { 'escape': false() }";

        await Assert.That(V40($"json-to-xml({input})//*:string/string-to-codepoints(.)")).IsEqualTo("12|133|8232|7");
        await Assert.That(V40($"json-to-xml({plain})//*:string/string-to-codepoints(.)")).IsEqualTo("133|8232");
    }

    [Test]
    public async Task V40_EscapeFalse_KeepsAControlCharacterInAKeyAndInAnAttributeValue()
    {
        const string input = "'{\"\\u000B\\u0085\":\"\\u0001\"}', map { 'escape': false() }";

        await Assert.That(V40($"json-to-xml({input})/*/*/@key/string-to-codepoints(.)")).IsEqualTo("11|133");
        await Assert.That(V40($"json-to-xml({input})/*/*/string-to-codepoints(.)")).IsEqualTo("1");
    }

    [Test]
    public async Task V40_Escape_ComparesTheKeysInEscapedForm() =>
        await Assert
            .That(V40("json-to-xml('{\"\\n\":1, \"\\u000A\":2}', map { 'escape': true(), 'duplicates': 'reject' })"))
            .IsEqualTo("error:FOJS0003");

    [Test]
    public async Task V40_Fallback_ReceivesTheEscapeSequenceAndReturnsAnAtomicValue()
    {
        await Assert
            .That(
                V40(
                    "json-to-xml('\"oh dear \\uDEAD\"', map { 'fallback': function($s) { upper-case($s) => substring(3) } })/*/string()"
                )
            )
            .IsEqualTo("oh dear DEAD");
        await Assert
            .That(V40("json-to-xml('\"a\\u0000c\"', map { 'fallback': number#1 })/*/string()"))
            .IsEqualTo("aNaNc");
        await Assert
            .That(V40("json-to-xml('\"a\\uFFFFc\"')/*/string() => string-to-codepoints() => string-join(' ')"))
            .IsEqualTo("97 65533 99");
        await Assert
            .That(V40("json-to-xml('\"a\"', map { 'escape': true(), 'fallback': function($s) { '?' } })"))
            .IsEqualTo("error:FOJS0005");
        await Assert
            .That(V40("json-to-xml('\"a\"', map { 'fallback': function($s) { (1, 2) } })/*/string()"))
            .IsEqualTo("a");
        await Assert
            .That(V40("json-to-xml('\"\\u0000\"', map { 'fallback': function($s) { (1, 2) } })"))
            .IsEqualTo("error:XPTY0004");
    }
}
