namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Json;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

/// <summary>
/// The options of <c>fn:parse-json</c>, <c>fn:json-doc</c>, and <c>fn:json-to-xml</c>: <c>escape</c>, <c>fallback</c>, and <c>duplicates</c>
/// under XPath 3.1 (Functions and Operators 3.1, 17.4), the options that XPath 4.0 does not define for a function, and the text of a
/// resource that <c>fn:json-doc</c> reads.
/// </summary>
public class JsonOptionsConformanceTests
{
    private const string Uri = "http://example.com/a.json";

    private static string V31(string expression, DocumentsHarness.FakeResolver? resolver = null) =>
        DocumentsHarness.Run(expression, resolver, version: XPathVersion.V31);

    private static string V40(string expression, DocumentsHarness.FakeResolver? resolver = null) =>
        DocumentsHarness.Run(expression, resolver, version: XPathVersion.V40);

    [Test]
    [Arguments("""deep-equal(parse-json('{"x":"\\", "y":"\u0025"}', map{'escape':true()}), map{"x":"\\","y":"%"})""")]
    [Arguments("""deep-equal(parse-json('{"\\":"x", "\u0025":"y"}', map{'escape':true()}), map{"\\":"x","%":"y"})""")]
    [Arguments("""parse-json('"\\\/\"\r\t\u0020"', map{'escape':true()}) = '\\/"\r\t '""")]
    [Arguments("""string-to-codepoints(parse-json('"\uFFFF"')) = 65533""")]
    [Arguments("""string-to-codepoints(parse-json('"\b"')) = 65533""")]
    [Arguments("""string-to-codepoints(parse-json('["\f"]')?1) = 65533""")]
    [Arguments(
        """string-to-codepoints(Q{http://www.w3.org/2005/xpath-functions/map}keys(parse-json('{"\b":""}'))) = 65533"""
    )]
    [Arguments("""parse-json('"\b"', map{'fallback':lower-case#1}) = '\b'""")]
    [Arguments("""parse-json('"\uFFFF"', map{'fallback':lower-case#1}) = '\uffff'""")]
    [Arguments(
        """Q{http://www.w3.org/2005/xpath-functions/map}keys(parse-json('{"\uFFFF":""}', map{'fallback':lower-case#1})) = '\uffff'"""
    )]
    [Arguments("""parse-json('"\uD800"', map{'fallback':function($s){'??'}}) = '??'""")]
    [Arguments("""parse-json('"\u0041\u00e9"', map{'escape':true()}) = 'Aé'""")]
    [Arguments("""parse-json('"\ud83d\ude00"', map{'escape':true()}) = codepoints-to-string(128512)""")]
    [Arguments("""parse-json('"\ud800"', map{'escape':true()}) = '\uD800'""")]
    [Arguments("""parse-json('"a\u0000b"', map{'escape':true()}) = 'a\u0000b'""")]
    [Arguments(
        "deep-equal(parse-json('{\"a\":1, \"b\":2}', map{'duplicates': parse-xml('<a>use-first</a>')/a}), map{'a':1e0,'b':2e0})"
    )]
    public async Task V31_ParseJson_EscapeAndFallback_FollowTheSpecification(string expression) =>
        await Assert.That(V31(expression)).IsEqualTo("true");

    [Test]
    [Arguments("""parse-json('{"%":"x", "\u0025":"y"}', map{'escape':true(), 'duplicates':'reject'})""")]
    [Arguments("""parse-json('{"/":"x", "\/":"y"}', map{'escape':true(), 'duplicates':'reject'})""")]
    [Arguments("""parse-json('{"\u000a\u0025":"x", "\n%":"y"}', map{'escape':true(), 'duplicates':'reject'})""")]
    [Arguments("""json-to-xml('{"\n":1, "\u000A":2}', map{'escape':true(), 'duplicates':'reject'})""")]
    public async Task V31_DuplicateKeys_AreComparedAfterTheEscapeSequencesAreResolved(string expression) =>
        await Assert.That(V31(expression)).IsEqualTo("error:FOJS0003");

    [Test]
    [Arguments("""parse-json('"x"', map{'escape':true(), 'fallback':function($s){'?'}})""", "error:FOJS0005")]
    [Arguments("""json-to-xml('"x"', map{'escape':true(), 'fallback':function($s){'?'}})""", "error:FOJS0005")]
    [Arguments(
        """json-to-xml('{"a":"\uDA00", "\uDD00":"bell"}', map{'escape':true(), 'fallback':function($s){'??' || $s}})""",
        "error:FOJS0005"
    )]
    [Arguments("""parse-json('{"\b":""}', map{'fallback':error(QName('','USER9999'), ?)})""", "error:{}USER9999")]
    [Arguments("""parse-json('{"\uFFFF":""}', map{'fallback':abs#1})""", "error:XPTY0004")]
    [Arguments("""parse-json('"\uD800"', map{'fallback':function($s){1}})""", "error:XPTY0004")]
    public async Task V31_Fallback_Errors(string expression, string expected) =>
        await Assert.That(V31(expression)).IsEqualTo(expected);

    [Test]
    [Arguments(
        """string-join(json-to-xml('{"a":"\u000C", "\u0007":"bell"}', map{'escape':true()})/*/*/(@key || '=' || .), '|')""",
        """a=\f|\u0007=bell"""
    )]
    [Arguments(
        """string-join(json-to-xml('{"a":"\u000C", "\u0007":"bell"}', map{'escape':true()})/*/*/(string(@escaped) || string(@escaped-key)), '|')""",
        "true|true"
    )]
    [Arguments(
        """string-join(json-to-xml('{"a":"\u000C", "\u0007":"bell"}', map{'escape':false()})/*/*/(@key || '=' || .), '|')""",
        "a=\uFFFD|\uFFFD=bell"
    )]
    [Arguments(
        """string-join(json-to-xml('{"a":"\u000C", "\u0007":"bell"}', map{'escape':false(), 'fallback':function($s){'??'}})/*/*/(@key || '=' || .), '|')""",
        "a=??|??=bell"
    )]
    [Arguments(
        """json-to-xml('"oh dear \uDEAD"', map{'fallback':function($s){upper-case($s) => substring(3)}})/*/string()""",
        "oh dear DEAD"
    )]
    [Arguments("""json-to-xml('"\u005c"')/*/string()""", """\""")]
    [Arguments("""json-to-xml('"\\\/\"\r\t\u0020"', map{'escape':true()})/*/string()""", """\\/"\r\t """)]
    [Arguments("""json-to-xml('"\\\/\"\r\t\u0020"', map{'escape':true()})/*/@escaped/string()""", "true")]
    [Arguments("""json-to-xml('{"a\\":3}', map{'escape':true()})/*/*/@escaped-key/string()""", "true")]
    public async Task V31_JsonToXml_EscapeAndFallback_FollowTheSpecification(string expression, string expected) =>
        await Assert.That(V31(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("""deep-equal(parse-json('{"a":1}', map{'validate':true()}), map{'a':1e0})""")]
    [Arguments("""deep-equal(parse-json('1', map{'number-parser':xs:decimal#1}), 1e0)""")]
    [Arguments("""deep-equal(parse-json('1', map{'spec':'RFC4627'}), 1e0)""")]
    [Arguments("""json-to-xml('[1]', map{'number-parser':xs:integer#1})/*/*/string() = '1'""")]
    public async Task V31_OptionsOfXPath40_AreIgnored(string expression) =>
        await Assert.That(V31(expression)).IsEqualTo("true");

    [Test]
    [Arguments("""parse-json('{"a":1, "b":2}', map{'validate':true()})""")]
    [Arguments("""parse-json('1', map{'number-parser':xs:decimal#1})""")]
    [Arguments("""parse-json('{"a":1, "b":2.01e0}', map{'number-parser':xs:decimal#1})""")]
    [Arguments("""parse-json('1', map{'spec':'RFC4627'})""")]
    [Arguments("""parse-json('1', map{'unknown':1})""")]
    [Arguments("""parse-json('1', map{1:1})""")]
    [Arguments("""json-to-xml('[1]', map{'number-parser':xs:integer#1})""")]
    [Arguments(
        """json-to-xml('{"a":1, "b":2.01}', map{'number-parser':function($x){$x => xs:double() => xs:integer()}})"""
    )]
    [Arguments("""json-to-xml('[1]', map{'null':1})""")]
    [Arguments("""json-to-xml('[1]', map{'number-format':'decimal'})""")]
    [Arguments("""json-to-xml('[1]', map{'unknown':1})""")]
    public async Task V40_AnOptionThatTheFunctionDoesNotDefine_IsATypeError(string expression) =>
        await Assert.That(V40(expression)).IsEqualTo("error:XPTY0004");

    [Test]
    [Arguments("""string(parse-json('1', map{QName('urn:example', 'option'):1}))""", "1")]
    [Arguments("""json-to-xml('[1]', map{QName('urn:example', 'option'):1})/*/*/string()""", "1")]
    [Arguments("""string(parse-json('1', map{'retain-order':true()}))""", "1")]
    [Arguments("""json-to-xml('[1]', map{'validate':true()})""", "error:FOJS0004")]
    [Arguments(
        """json-to-xml('[1]', map{'validate':false(), 'escape':false(), 'liberal':false()})/*/*/string()""",
        "1"
    )]
    [Arguments("""parse-json('"\u0041"', map{'null':(), 'number-format':'double', 'escape':false()})""", "A")]
    [Arguments("""parse-json('"\u0000"', map{'fallback':fn { void#1 }})""", "error:FOTY0013")]
    [Arguments("""parse-json('"\u0000"', map{'fallback':function($s){['x']}})""", "x")]
    [Arguments("""parse-json('"\u0000"', map{'fallback':function($s){[]}})""", "error:XPTY0004")]
    [Arguments("""parse-json('"\u0000"', map{'fallback':function($s){map{}}})""", "error:FOTY0013")]
    [Arguments("""json-to-xml('"a\u0000c"', map{'fallback':fn { void#1 }})""", "error:FOTY0013")]
    public async Task V40_DefinedOptions_AreAccepted(string expression, string expected) =>
        await Assert.That(V40(expression)).IsEqualTo(expected);

    [Test]
    public async Task V40_JsonDoc_RejectsTheValidateOption()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, "[1]");

        await Assert.That(V40($"json-doc('{Uri}', map{{'validate':true()}})", resolver)).IsEqualTo("error:XPTY0004");
        await Assert
            .That(V31($"deep-equal(json-doc('{Uri}', map{{'validate':true()}}), [1e0])", resolver))
            .IsEqualTo("true");
    }

    [Test]
    [Arguments("[1,\f2]")]
    [Arguments("[1]\0")]
    [Arguments("\0[1]")]
    [Arguments("[\"a\0b\"]")]
    [Arguments("[1]\u000B")]
    public async Task JsonDoc_LeavesTheCharactersOfTheTextToTheParser(string content)
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, content);

        await Assert.That(V31($"json-doc('{Uri}')", resolver)).IsEqualTo("error:FOJS0001");
        await Assert.That(V40($"json-doc('{Uri}')", resolver)).IsEqualTo("error:FOJS0001");
    }

    [Test]
    public async Task JsonDoc_ANonCharacterInAString_IsReplaced()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, "[\"\uFFFF\"]");

        await Assert.That(V31($"string-to-codepoints(json-doc('{Uri}')?1) = 65533", resolver)).IsEqualTo("true");
        await Assert.That(V31($"json-doc('{Uri}', map{{'fallback':function($s){{'?'}}}})?1", resolver)).IsEqualTo("?");
        await Assert.That(V40($"string-to-codepoints(json-doc('{Uri}')?1) = 65533", resolver)).IsEqualTo("true");
        await Assert.That(V40($"json-doc('{Uri}', map{{'fallback':function($s){{'?'}}}})?1", resolver)).IsEqualTo("?");
    }

    [Test]
    [Arguments(new byte[] { 0x5B, 0x22, 0xE9, 0x22, 0x5D })]
    [Arguments(new byte[] { 0x5B, 0x22, 0xED, 0xA0, 0x80, 0x22, 0x5D })]
    [Arguments(new byte[] { 0x5B, 0x22, 0xC0, 0xAF, 0x22, 0x5D })]
    public async Task JsonDoc_BytesThatAreNoUtf8_RaiseFOUT1200(byte[] content)
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, content);

        await Assert.That(V31($"json-doc('{Uri}')", resolver)).IsEqualTo("error:FOUT1200");
        await Assert.That(V40($"json-doc('{Uri}')", resolver)).IsEqualTo("error:FOUT1200");
    }

    [Test]
    public async Task V31_JsonDoc_ADocumentThatIsValid_StillParses()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(
            Uri,
            new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes("[\"\u00E9\"]")).ToArray()
        );

        await Assert.That(V31($"json-doc('{Uri}')?1", resolver)).IsEqualTo("é");
    }

    [Test]
    public async Task V31_UnparsedText_StillRejectsWhatIsNoXmlCharacter()
    {
        var nul = new DocumentsHarness.FakeResolver().Add(Uri, "a\0b");
        var latin1 = new DocumentsHarness.FakeResolver().Add(Uri, new byte[] { 0x61, 0xE9 });

        await Assert.That(V31($"unparsed-text('{Uri}')", nul)).IsEqualTo("error:FOUT1200");
        await Assert.That(V31($"unparsed-text('{Uri}')", latin1)).IsEqualTo("error:FOUT1190");
    }
}
