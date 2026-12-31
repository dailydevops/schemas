namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Json;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

/// <summary>
/// <c>fn:json-to-xml</c> and <c>fn:xml-to-json</c> against the QT3 cases of XPath and XQuery 3.1: the lexical form of numbers, the byte order mark,
/// the base URI of the result, and the validation of the XML representation of JSON.
/// </summary>
public class JsonXmlConformanceTests
{
    private const string Ns = "http://www.w3.org/2005/xpath-functions";

    private static string V31(string expression) => DocumentsHarness.Run(expression, version: XPathVersion.V31);

    private static string RunBoolean(string expression, string baseUri)
    {
        var builder = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V31);
        _ = builder.WithBaseUri(new Uri(baseUri));

        var compiled = XPathExpression.TryCompile(expression, builder.Build(), XPathEngine.AllSlots);
        using var context = new XPathEvaluationContext();
        try
        {
            var value = compiled.Expression!.TryEvaluate(context).Value;
            return value.Count == 1 && value[0].TryGetBoolean(out var flag) ? flag.ToString() : "not a boolean";
        }
        catch (XPathException failure)
        {
            return $"error:{failure.Diagnostic.Code}";
        }
    }

    [Test]
    [Arguments("23E0", "23E0")]
    [Arguments("0.23e+02", "0.23e+02")]
    [Arguments("-0", "-0")]
    [Arguments("1.50", "1.50")]
    [Arguments("1e999", "1e999")]
    public async Task JsonToXml_Numbers_KeepTheirLexicalForm(string json, string expected)
    {
        await Assert.That(V31($"json-to-xml('{json}')/*/string()")).IsEqualTo(expected);
        await Assert.That(V31($"json-to-xml('{json}', map {{}})/*/string()")).IsEqualTo(expected);
        await Assert.That(V31($"json-to-xml('[{json}]')/*/*/string()")).IsEqualTo(expected);
    }

    [Test]
    public async Task ParseJson_Numbers_AreStillDoubles()
    {
        await Assert.That(V31("parse-json('23E0') instance of xs:double")).IsEqualTo("true");
        await Assert.That(V31("parse-json('0.23e+02') = 23")).IsEqualTo("true");
    }

    [Test]
    public async Task JsonToXml_AByteOrderMark_IsIgnored()
    {
        await Assert.That(V31("json-to-xml(codepoints-to-string(65279) || '[1]')/*/*/string()")).IsEqualTo("1");
        await Assert.That(V31("json-to-xml(codepoints-to-string(65279) || '[1]', map {})/*/*/string()")).IsEqualTo("1");
        await Assert.That(V31("json-to-xml(codepoints-to-string(65279))")).IsEqualTo("error:FOJS0001");
        await Assert.That(V31("json-to-xml('[1]' || codepoints-to-string(65279))")).IsEqualTo("error:FOJS0001");
        await Assert
            .That(V31("json-to-xml(codepoints-to-string((65279, 65279)) || '[1]')"))
            .IsEqualTo("error:FOJS0001");
    }

    [Test]
    public async Task ParseJson_AByteOrderMark_StaysAnError() =>
        await Assert.That(V31("parse-json(codepoints-to-string(65279) || '[1]')")).IsEqualTo("error:FOJS0001");

    [Test]
    [Arguments("static-base-uri() eq base-uri(json-to-xml('true'))")]
    [Arguments("static-base-uri() eq base-uri(json-to-xml('true', map {}))")]
    [Arguments("empty(document-uri(json-to-xml('true')))")]
    public async Task JsonToXml_UnderAStaticBaseUri_HasItAsBaseUri(string query) =>
        await Assert.That(RunBoolean(query, "http://example.com/base/")).IsEqualTo("True");

    [Test]
    public async Task JsonToXml_WithoutAStaticBaseUri_HasNoBaseUri() =>
        await Assert.That(V31("empty(base-uri(json-to-xml('true')))")).IsEqualTo("true");

    [Test]
    public async Task XmlToJson_EscapedOnAnyElement_IsAValidBooleanAndIgnoredBeyondStrings()
    {
        await Assert
            .That(
                V31(
                    $"xml-to-json(parse-xml('<map xmlns=\"{Ns}\" escaped=\"0\"><string key=\"\\t\">tab</string></map>'))"
                )
            )
            .IsEqualTo("{\"\\\\t\":\"tab\"}");
        await Assert.That(V31($"xml-to-json(parse-xml('<null xmlns=\"{Ns}\" escaped=\"true\"/>'))")).IsEqualTo("null");
        await Assert
            .That(V31($"xml-to-json(parse-xml('<array xmlns=\"{Ns}\" escaped=\"maybe\"/>'))"))
            .IsEqualTo("error:FOJS0006");
    }

    [Test]
    [Arguments("<j:map xmlns:j=\"" + Ns + "\" j:base=\"http://www.w3.org\"><j:string key=\"t\">tab</j:string></j:map>")]
    [Arguments("<j:map xmlns:j=\"" + Ns + "\"><j:string key=\"t\" j:other=\"1\">tab</j:string></j:map>")]
    public async Task XmlToJson_AnAttributeInTheJsonNamespace_RaisesFOJS0006(string xml) =>
        await Assert.That(V31($"xml-to-json(parse-xml('{xml}'))")).IsEqualTo("error:FOJS0006");

    [Test]
    public async Task XmlToJson_AnAttributeInAnotherNamespace_IsIgnored() =>
        await Assert
            .That(V31($"xml-to-json(parse-xml('<map xmlns=\"{Ns}\" xmlns:x=\"urn:x\" x:a=\"1\"/>'))"))
            .IsEqualTo("{}");

    [Test]
    [Arguments("<string key=\"1\">1</string><string key=\"\\u0031\" escaped-key=\"true\">1</string>")]
    [Arguments(
        "<string key=\"\\n\" escaped-key=\"true\">1</string><string key=\"\\u000a\" escaped-key=\"true\">2</string>"
    )]
    [Arguments(
        "<string key=\"\\u000A\" escaped-key=\"true\">1</string><string key=\"\\u000a\" escaped-key=\"true\">2</string>"
    )]
    public async Task XmlToJson_KeysThatAreEqualAfterUnescaping_RaiseFOJS0006(string members) =>
        await Assert
            .That(V31($"xml-to-json(parse-xml('<map xmlns=\"{Ns}\">{members}</map>'))"))
            .IsEqualTo("error:FOJS0006");

    [Test]
    public async Task XmlToJson_KeysThatDifferAfterUnescaping_AreKept() =>
        await Assert
            .That(
                V31(
                    $"xml-to-json(parse-xml('<map xmlns=\"{Ns}\"><string key=\"\\&quot;\" escaped-key=\" true \">1</string><string key=\"\\&quot;\" escaped-key=\" false \">0</string></map>'))"
                )
            )
            .IsEqualTo("{\"\\\"\":\"1\",\"\\\\\\\"\":\"0\"}");
}
