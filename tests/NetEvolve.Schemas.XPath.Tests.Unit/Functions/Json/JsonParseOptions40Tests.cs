namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Json;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

/// <summary>
/// The XPath 4.0 options of <c>fn:parse-json</c> and <c>fn:json-doc</c>: the option that sets the value of JSON null, <c>number-format</c>, <c>retain-order</c>, the
/// reworked <c>escape</c> option, and the permitted characters. XPath 3.1 keeps its rules.
/// </summary>
public class JsonParseOptions40Tests
{
    private const string Uri = "http://example.com/a.json";

    private static string V40(string expression, DocumentsHarness.FakeResolver? resolver = null) =>
        DocumentsHarness.Run(expression, resolver, version: XPathVersion.V40);

    private static string V31(string expression, DocumentsHarness.FakeResolver? resolver = null) =>
        DocumentsHarness.Run(expression, resolver, version: XPathVersion.V31);

    [Test]
    public async Task V40_EmptyOptions_UseTheDefaults()
    {
        await Assert.That(V40("parse-json('\"A\"', ())")).IsEqualTo("A");
        await Assert.That(V31("parse-json('\"A\"', ())")).StartsWith("error:");
    }

    [Test]
    [Arguments("parse-json('[\"a\", null, \"b\"]', map { 'null': 42 })?2", "42")]
    [Arguments("parse-json('[\"a\", null, \"b\"]', map { 'null': false() })?2", "false")]
    [Arguments(
        "parse-json('[\"a\", null]', map { 'null': () }) => Q{http://www.w3.org/2005/xpath-functions/array}size()",
        "2"
    )]
    [Arguments("parse-json('[\"a\", null]', map { 'null': xs:hexBinary('') })?2 instance of xs:hexBinary", "true")]
    [Arguments("parse-json('null', map { 'null': 7 })", "7")]
    [Arguments("parse-json('[\"a\", null]', map { 'null': 1 to 10 })", "error:XPTY0004")]
    public async Task V40_NullOption_IsTheValueOfJsonNull(string expression, string expected) =>
        await Assert.That(V40(expression)).IsEqualTo(expected);

    [Test]
    public async Task V31_NullOption_IsIgnored() =>
        await Assert.That(V31("parse-json('[\"a\", null]', map { 'null': 42 })?2")).IsEqualTo("");

    [Test]
    [Arguments(
        "parse-json('{\"a\":1, \"b\":2.01}', map { 'number-format': 'decimal' })?a instance of xs:integer",
        "true"
    )]
    [Arguments(
        "parse-json('{\"a\":1, \"b\":2.01}', map { 'number-format': 'decimal' })?b instance of xs:decimal",
        "true"
    )]
    [Arguments("parse-json('{\"a\":1, \"b\":2.01}', map { 'number-format': 'decimal' })?b = 2.01", "true")]
    [Arguments("parse-json('2.0', map { 'number-format': 'decimal' }) instance of xs:integer", "true")]
    [Arguments("parse-json('1.5e2', map { 'number-format': 'decimal' }) instance of xs:integer", "true")]
    [Arguments(
        "parse-json('2.12345678901234567890', map { 'number-format': 'decimal' }) = 2.12345678901234567890",
        "true"
    )]
    [Arguments("parse-json('[1, 1.2, 0.1e0]', map { 'number-format': 'adaptive' })?1 instance of xs:integer", "true")]
    [Arguments("parse-json('[1, 1.2, 0.1e0]', map { 'number-format': 'adaptive' })?2 instance of xs:decimal", "true")]
    [Arguments("parse-json('[1, 1.2, 0.1e0]', map { 'number-format': 'adaptive' })?3 instance of xs:double", "true")]
    [Arguments("parse-json('0.5', map { 'number-format': 'double' }) instance of xs:double", "true")]
    [Arguments("parse-json('1')  instance of xs:double", "true")]
    [Arguments("parse-json('1', map { 'number-format': 'scientific' })", "error:XPTY0004")]
    [Arguments("parse-json('1', map { 'number-format': 1 })", "error:XPTY0004")]
    public async Task V40_NumberFormat_SelectsTheTypeOfANumber(string expression, string expected) =>
        await Assert.That(V40(expression)).IsEqualTo(expected);

    [Test]
    public async Task V31_NumberFormat_IsIgnored() =>
        await Assert
            .That(V31("parse-json('1', map { 'number-format': 'decimal' }) instance of xs:double"))
            .IsEqualTo("true");

    [Test]
    [Arguments("true()", "[1]")]
    [Arguments("false()", "[1]")]
    public async Task V40_RetainOrder_IsABooleanOption(string value, string json)
    {
        await Assert
            .That(
                V40(
                    $"parse-json('{json}', map {{ 'retain-order': {value} }}) => Q{{http://www.w3.org/2005/xpath-functions/array}}size()"
                )
            )
            .IsEqualTo("1");
        await Assert.That(V40("parse-json('[1]', map { 'retain-order': 'yes' })")).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task V40_RetainOrder_KeepsTheKeysInTheOrderOfTheInput() =>
        await Assert
            .That(
                V40(
                    "parse-json('{\"b\":1,\"a\":2,\"c\":3}', map { 'retain-order': true() }) => Q{http://www.w3.org/2005/xpath-functions/map}keys() => string-join('')"
                )
            )
            .IsEqualTo("bac");

    [Test]
    public async Task V40_Escape_KeepsOnlyTheSpecialCharactersInEscapedForm()
    {
        // The backslash and the controls stay escaped; every other escape sequence is resolved.
        await Assert
            .That(V40("parse-json('\"\\\\ \\u0025 \\/ \\n\"', map { 'escape': true() })"))
            .IsEqualTo("\\\\ % / \\n");
        await Assert
            .That(
                V40(
                    "parse-json('{\"\\\\\":\"x\", \"\\u0025\":\"y\"}', map { 'escape': true() }) => Q{http://www.w3.org/2005/xpath-functions/map}keys() => sort() => string-join('|')"
                )
            )
            .IsEqualTo("%|\\\\");
        await Assert.That(V40("parse-json('\"\\u0007\"', map { 'escape': true() })")).IsEqualTo("\\u0007");
        await Assert.That(V31("parse-json('\"\\u0025\"', map { 'escape': true() })")).IsEqualTo("\\u0025");
    }

    [Test]
    [Arguments("{\"%\":\"x\", \"\\u0025\":\"y\"}")]
    [Arguments("{\"/\":\"x\", \"\\/\":\"y\"}")]
    [Arguments("{\"\\u000a\\u0025\":\"x\", \"\\n%\":\"y\"}")]
    public async Task V40_Escape_ComparesTheKeysInEscapedForm(string json) =>
        await Assert
            .That(V40($"parse-json('{json}', map {{ 'escape': true(), 'duplicates': 'reject' }})"))
            .IsEqualTo("error:FOJS0003");

    [Test]
    public async Task V40_Fallback_WithEscape_RaisesFOJS0005() =>
        await Assert
            .That(V40("parse-json('\"a\"', map { 'escape': true(), 'fallback': function($s) { '?' } })"))
            .IsEqualTo("error:FOJS0005");

    [Test]
    public async Task V40_Fallback_ReplacesACharacterThatIsNotPermitted()
    {
        // U+FFFF is no permitted character; the escape sequence goes to the fallback function, U+FFFD without one.
        await Assert.That(V40("parse-json('\"\\uFFFF\"') => string-to-codepoints()")).IsEqualTo("65533");
        await Assert.That(V40("parse-json('\"\\uFFFF\"', map { 'fallback': lower-case#1 })")).IsEqualTo("\\uffff");
        await Assert.That(V40("parse-json('\"a\\u0000c\"', map { 'fallback': number#1 })")).IsEqualTo("aNaNc");
        await Assert
            .That(V40("parse-json('\"a\\u0000c\"', map { 'fallback': function($s) { 'INVALID' } })"))
            .IsEqualTo("aINVALIDc");
        await Assert.That(V40("parse-json('\"\\u0001\"') => string-to-codepoints()")).IsEqualTo("1");
        await Assert.That(V31("parse-json('\"\\uFFFF\"') => string-to-codepoints()")).IsEqualTo("65535");
    }

    [Test]
    public async Task V40_JsonDoc_TakesTheSameOptions()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, "[1, null, 2.5]");

        await Assert.That(V40($"json-doc('{Uri}', ())?1 = 1", resolver)).IsEqualTo("true");
        await Assert.That(V40($"json-doc('{Uri}', map {{ 'null': 42 }})?2", resolver)).IsEqualTo("42");
        await Assert
            .That(V40($"json-doc('{Uri}', map {{ 'number-format': 'decimal' }})?3 instance of xs:decimal", resolver))
            .IsEqualTo("true");
        await Assert.That(V40($"json-doc('{Uri}', map {{ 'null': 1 to 2 }})", resolver)).IsEqualTo("error:XPTY0004");
        await Assert
            .That(V40($"json-doc('{Uri}', map {{ 'null': 42 }})?2", new DocumentsHarness.FakeResolver().Deny(Uri)))
            .IsEqualTo("error:FOUT1170");
        await Assert.That(V40($"json-doc('{Uri}', map {{ 'null': 42 }})?2")).IsEqualTo("error:FOUT1170");
    }

    [Test]
    public async Task V40_TheQNameFnNull_IsSerializedAsJsonNull() =>
        await Assert
            .That(
                V40(
                    "parse-json('[\"a\", null]', map { 'null': xs:QName('fn:null') }) => serialize(map { 'method': 'json', 'indent': false() })"
                )
            )
            .IsEqualTo("[\"a\",null]");

    [Test]
    public async Task V40_Strings_KeepCharactersBeyondTheBasicPlane()
    {
        await Assert.That(V40("parse-json('\"\\uD83D\\uDE00\"') => string-to-codepoints()")).IsEqualTo("128512");
        await Assert
            .That(V40("parse-json('\"\\uD83D\\uDE00\"', map { 'escape': true() }) => string-to-codepoints()"))
            .IsEqualTo("128512");
        await Assert
            .That(V40("parse-json('\"' || codepoints-to-string(128512) || '\"') => string-to-codepoints()"))
            .IsEqualTo("128512");
        await Assert
            .That(
                V40(
                    "parse-json('\"' || codepoints-to-string(128512) || '\"', map { 'escape': true() }) => string-length()"
                )
            )
            .IsEqualTo("1");
    }

    [Test]
    public async Task V40_Escape_WritesTheControlCharactersAndUnpairedSurrogatesInEscapedForm()
    {
        await Assert
            .That(V40("parse-json('\"\\u007F\\u0085\"', map { 'escape': true() })"))
            .IsEqualTo("\\u007F\\u0085");
        await Assert.That(V40("parse-json('\"\\uDEAD\"', map { 'escape': true() })")).IsEqualTo("\\uDEAD");
        await Assert
            .That(V40("parse-json('\"\\uFFFF\\u0000\"', map { 'escape': true() })"))
            .IsEqualTo("\\uFFFF\\u0000");
        await Assert
            .That(V40("parse-json('\"\\b\\f\\r\\t\\\"\"', map { 'escape': true() })"))
            .IsEqualTo("\\b\\f\\r\\t\"");
        await Assert.That(V40("parse-json('\"\\uDEAD\"') => string-to-codepoints()")).IsEqualTo("65533");
        await Assert
            .That(V40("parse-json('\"\\uD83Dx\"', map { 'fallback': function($s) { '[' || $s || ']' } })"))
            .IsEqualTo("[\\uD83D]x");
    }

    [Test]
    public async Task V40_UnknownEscapeSequences_AreAnErrorUnlessLiberal()
    {
        await Assert.That(V40("parse-json('\"\\q\"')")).IsEqualTo("error:FOJS0001");
        await Assert.That(V40("parse-json('\"\\q\"', map { 'liberal': true() })")).IsEqualTo("q");
        await Assert.That(V40("parse-json('\"\\u12\"')")).IsEqualTo("error:FOJS0001");
        await Assert.That(V40("parse-json(codepoints-to-string(65279))")).IsEqualTo("error:FOJS0001");
    }

    [Test]
    public async Task V40_Numbers_OfTheDecimalAndAdaptiveFormats()
    {
        await Assert
            .That(V40("parse-json('-5', map { 'number-format': 'decimal' }) instance of xs:integer"))
            .IsEqualTo("true");
        await Assert
            .That(V40("parse-json('1e-2', map { 'number-format': 'decimal' }) instance of xs:decimal"))
            .IsEqualTo("true");
        await Assert
            .That(V40("parse-json('1E2', map { 'number-format': 'adaptive' }) instance of xs:double"))
            .IsEqualTo("true");
        await Assert.That(V40("parse-json('-1.5', map { 'number-format': 'adaptive' }) = -1.5")).IsEqualTo("true");
        await Assert.That(V40("parse-json('1e999', map { 'number-format': 'decimal' })")).StartsWith("error:");
        await Assert
            .That(V40("parse-json('1e999', map { 'number-format': 'adaptive' }) = xs:double('INF')"))
            .IsEqualTo("true");
        await Assert
            .That(V40("parse-json('[1.5]', map { 'number-format': 'decimal' })?1 instance of xs:decimal"))
            .IsEqualTo("true");
    }

    [Test]
    public async Task V40_OptionValues_AreChecked()
    {
        await Assert.That(V40("parse-json('1', map { 'duplicates': 'amalgamate' })")).IsEqualTo("error:FOJS0005");
        await Assert.That(V40("parse-json('1', map { 'liberal': 'yes' })")).IsEqualTo("error:XPTY0004");
        await Assert.That(V40("parse-json('1', map { 'fallback': (), 'escape': true() }) = 1")).IsEqualTo("true");
        await Assert.That(V40("parse-json('1', map { 'fallback': 'x' })")).IsEqualTo("error:XPTY0004");
        await Assert.That(V40("parse-json('1', 5)")).IsEqualTo("error:XPTY0004");
        await Assert
            .That(V40("parse-json('{\"a\":1,\"a\":2}', map { 'duplicates': 'use-last' })?a = 2"))
            .IsEqualTo("true");
        await Assert
            .That(V40("parse-json('{\"a\":1,\"a\":2}', map { 'duplicates': 'reject' })"))
            .IsEqualTo("error:FOJS0003");
    }
}
