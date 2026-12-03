namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Json;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:json-to-xml</c> and <c>fn:xml-to-json</c> (Functions and Operators 3.1, 17.1 and 17.2): the XML representation of JSON.</summary>
public class JsonXmlFunctionTests
{
    private const string Ns = "http://www.w3.org/2005/xpath-functions";

    private static string Run(string expression)
    {
        var compiled = MapFixture.TryCompile(expression, out var diagnostic)
            ?? throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        try
        {
            return ArithmeticFixture.Describe(compiled.Evaluate(context));
        }
        catch (XPathException failure)
        {
            return $"error:{failure.Diagnostic.Code}";
        }
    }

    [Test]
    [Arguments("fn:json-to-xml(())", "()")]
    [Arguments("fn:json-to-xml('null')/*/local-name()", "string:null")]
    [Arguments("fn:json-to-xml('true')/*/string()", "string:true")]
    [Arguments("fn:json-to-xml('1.5')/*/string()", "string:1.5")]
    [Arguments("fn:json-to-xml('\"a<b&c\"')/*/string()", "string:a<b&c")]
    [Arguments("fn:json-to-xml('[1, \"x\"]')/*/local-name()", "string:array")]
    [Arguments("fn:json-to-xml('[1, \"x\"]')/*/*[2]/local-name()", "string:string")]
    [Arguments("fn:json-to-xml('{\"a\": [1, true, null]}')/*/*[1]/@key/string()", "string:a")]
    [Arguments("fn:json-to-xml('{\"a\": [1, true, null]}')/*/*[1]/*[3]/local-name()", "string:null")]
    [Arguments("fn:json-to-xml('{\"a\": 1}')/*/namespace-uri() => string()", "string:" + Ns)]
    [Arguments("count(fn:json-to-xml('{\"a\":1,\"a\":2}')/*/*)", "integer:2")]
    [Arguments("count(fn:json-to-xml('{\"a\":1,\"a\":2}', map { 'duplicates': 'retain' })/*/*)", "integer:2")]
    [Arguments("count(fn:json-to-xml('{\"a\":1,\"a\":2}', map { 'duplicates': 'use-first' })/*/*)", "integer:1")]
    [Arguments("fn:json-to-xml('{\"a\":1,\"a\":2}', map { 'duplicates': 'use-first' })/*/*/string()", "string:1")]
    [Arguments("fn:json-to-xml('\"a\\nb\"', map { 'escape': true() })/*/@escaped/string()", "string:true")]
    [Arguments("fn:json-to-xml('\"a\\nb\"', map { 'escape': true() })/*/string()", "string:a\\nb")]
    [Arguments("empty(fn:json-to-xml('\"ab\"', map { 'escape': true() })/*/@escaped)", "boolean:True")]
    [Arguments("fn:json-to-xml('{\"a\\nb\": 1}', map { 'escape': true() })/*/*/@escaped-key/string()", "string:true")]
    [Arguments("fn:json-to-xml('{\"a\\nb\": 1}')/*/*/@key/string() => string-length()", "integer:3")]
    [Arguments("fn:json-to-xml('{\"a\":1,}', map { 'liberal': true() })/*/*/@key/string()", "string:a")]
    [Arguments("fn:json-to-xml('1', map { 'validate': false() })/*/string()", "string:1")]
    public async Task JsonToXml_BuildsTheRepresentation(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("fn:json-to-xml('[1,')", "FOJS0001")]
    [Arguments("fn:json-to-xml('')", "FOJS0001")]
    [Arguments("fn:json-to-xml('{\"a\":1,\"a\":2}', map { 'duplicates': 'reject' })", "FOJS0003")]
    [Arguments("fn:json-to-xml('1', map { 'validate': true() })", "FOJS0004")]
    [Arguments("fn:json-to-xml('1', map { 'duplicates': 'use-last' })", "FOJS0005")]
    [Arguments("fn:json-to-xml('1', map { 'duplicates': 'bogus' })", "FOJS0005")]
    [Arguments("fn:json-to-xml('1', map { 'liberal': 'yes' })", "XPTY0004")]
    [Arguments("fn:json-to-xml('1', map { 'validate': 1 })", "XPTY0004")]
    [Arguments("fn:json-to-xml('1', 1)", "XPTY0004")]
    public async Task JsonToXml_WithABadInput_RaisesTheError(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo($"error:{code}");
    }

    [Test]
    [Arguments("fn:xml-to-json(())", "()")]
    [Arguments("null", "string:null")]
    [Arguments("true", "string:true")]
    [Arguments("false", "string:false")]
    [Arguments("12", "string:12")]
    [Arguments("-1.5", "string:-1.5")]
    [Arguments("\"a\"", "string:\"a\"")]
    [Arguments("[]", "string:[]")]
    [Arguments("{}", "string:{}")]
    [Arguments("[1, true, null, \"x\"]", "string:[1,true,null,\"x\"]")]
    [Arguments("{\"a\": [1, {\"b\": null}], \"c\": \"d\"}", "string:{\"a\":[1,{\"b\":null}],\"c\":\"d\"}")]
    [Arguments("\"a/b\"", "string:\"a\\/b\"")]
    [Arguments("\"q\\\"\\\\\"", "string:\"q\\\"\\\\\"")]
    [Arguments("\"\\n\\t\\r\"", "string:\"\\n\\t\\r\"")]
    [Arguments("\"\\u0001\"", "string:\"\uFFFD\"")]
    [Arguments("\"\\u0085\"", "string:\"\\u0085\"")]
    [Arguments("\"\\u007f\"", "string:\"\\u007F\"")]
    [Arguments("\"\u00e9\"", "string:\"\u00e9\"")]
    [Arguments("{\"a\\nb\": 1}", "string:{\"a\\nb\":1}")]
    public async Task XmlToJson_AfterJsonToXml_RoundTrips(
        string json,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(json);
        var expression = json.StartsWith("fn:", StringComparison.Ordinal)
            ? json
            : $"fn:xml-to-json(fn:json-to-xml('{json}'))";

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task XmlToJson_WithEscapedStrings_KeepsValidEscapes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var xml = $"<string xmlns=\"{Ns}\" escaped=\"true\">a\\nb\\u0041</string>";

        await Assert.That(Run($"fn:xml-to-json(fn:parse-xml('{xml}'))")).IsEqualTo("string:\"a\\nb\\u0041\"");
        await Assert
            .That(Run($"fn:xml-to-json(fn:parse-xml('<string xmlns=\"{Ns}\" escaped=\"true\">a\\qb</string>'))"))
            .IsEqualTo("error:FOJS0007");
        await Assert
            .That(Run($"fn:xml-to-json(fn:parse-xml('<string xmlns=\"{Ns}\" escaped=\"true\">a\\u12</string>'))"))
            .IsEqualTo("error:FOJS0007");
    }

    [Test]
    [Arguments("a\"b/c", "string:\"a\\\"b\\/c\"")]
    [Arguments("a\\/b\"c", "string:\"a\\/b\\\"c\"")]
    [Arguments("a&#9;b&#10;c&#13;d", "string:\"a\\tb\\nc\\rd\"")]
    [Arguments("a&#x7F;b&#x85;c", "string:\"a\\u007Fb\\u0085c\"")]
    public async Task XmlToJson_WithEscapedStrings_EscapesBareCharacters(
        string content,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(content);
        var xml = $"<string xmlns=\"{Ns}\" escaped=\"true\">{content}</string>";

        await Assert.That(Run($"fn:xml-to-json(fn:parse-xml('{xml}'))")).IsEqualTo(expected);
    }

    // XML 1.0 cannot carry these characters, so the tree is built by hand.
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task XmlToJson_WithControlCharacters_EscapesThem(bool escaped, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var builder = new XmlTreeBuilder();
        builder.StartDocument(new XmlDeclaration("1.0", "utf-8", null));
        builder.StartElement(builder.Names.Intern(string.Empty, "string", Ns), default);
        builder.Attribute(
            builder.Names.Intern(string.Empty, "escaped", string.Empty),
            escaped ? "true".AsSpan() : "false".AsSpan()
        );
        builder.EndAttributes();
        builder.Text("a\b\f\u0001b".AsSpan(), XmlTextKind.Text);
        builder.EndElement(builder.Names.Intern(string.Empty, "string", Ns));
        builder.EndDocument();
        var tree = builder.Complete();

        var compiled = MapFixture.TryCompile("fn:xml-to-json(.)", out _)!;
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(new XPathNode(tree.Document)));

        await Assert
            .That(ArithmeticFixture.Describe(compiled.Evaluate(context)))
            .IsEqualTo("string:\"a\\b\\f\\u0001b\"");
    }

    [Test]
    public async Task XmlToJson_WithEscapedKeys_EscapesBareCharacters(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var xml = $"<map xmlns=\"{Ns}\"><null key=\"a&quot;b/c\\nd\" escaped-key=\"true\"/></map>";

        await Assert.That(Run($"fn:xml-to-json(fn:parse-xml('{xml}'))")).IsEqualTo("string:{\"a\\\"b\\/c\\nd\":null}");
    }

    [Test]
    [Arguments("\\\"\\\\\\/\\b\\f\\n\\r\\t\\u00e9")]
    public async Task XmlToJson_WithEscapedStrings_CopiesEveryValidEscape(
        string content,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(content);
        var xml = $"<string xmlns=\"{Ns}\" escaped=\"true\">{content}</string>";

        await Assert.That(Run($"fn:xml-to-json(fn:parse-xml('{xml}'))")).IsEqualTo($"string:\"{content}\"");
    }

    [Test]
    [Arguments("a\\uZZZZb")]
    [Arguments("a\\u00G0b")]
    [Arguments("a\\x")]
    public async Task XmlToJson_WithEscapedStrings_RejectsInvalidEscapes(
        string content,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(content);
        var xml = $"<string xmlns=\"{Ns}\" escaped=\"true\">{content}</string>";

        await Assert.That(Run($"fn:xml-to-json(fn:parse-xml('{xml}'))")).IsEqualTo("error:FOJS0007");
    }

    [Test]
    public async Task XmlToJson_WithEscapedStringEndingInBackslash_RaisesFOJS0007(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run($"fn:xml-to-json(fn:parse-xml('<string xmlns=\"{Ns}\" escaped=\"true\">a\\</string>'))"))
            .IsEqualTo("error:FOJS0007");
    }

    [Test]
    public async Task XmlToJson_AcceptsDocumentsElementsAndHandWrittenXml(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map =
            "<map xmlns=\""
            + Ns
            + "\"><!-- c --><number key=\"n\"> +1.0E0 </number><boolean key=\"b\">1</boolean>"
            + "<null key=\"z\"> </null><array key=\"a\"> <string>x</string> </array></map>";

        await Assert
            .That(Run($"fn:xml-to-json(fn:parse-xml('{map}'))"))
            .IsEqualTo("string:{\"n\":1,\"b\":true,\"z\":null,\"a\":[\"x\"]}");
        await Assert.That(Run($"fn:xml-to-json(fn:parse-xml('{map}')/*)")).StartsWith("string:{");
        await Assert
            .That(Run($"fn:xml-to-json(fn:parse-xml('<!-- a --><null xmlns=\"{Ns}\"/>'))"))
            .IsEqualTo("string:null");
    }

    [Test]
    public async Task XmlToJson_WithIndent_WritesLines(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = "fn:xml-to-json(fn:json-to-xml('{\"a\":[1,2],\"b\":{}}'), map { 'indent': true() })";

        await Assert.That(Run(expression)).IsEqualTo("string:{\n  \"a\": [\n    1,\n    2\n  ],\n  \"b\": {}\n}");
        await Assert
            .That(Run("fn:xml-to-json(fn:json-to-xml('[1]'), map { 'indent': false() })"))
            .IsEqualTo("string:[1]");
    }

    [Test]
    [Arguments("<a xmlns=\"" + Ns + "\"/>")]
    [Arguments("<null/>")]
    [Arguments("<null xmlns=\"" + Ns + "\">x</null>")]
    [Arguments("<null xmlns=\"" + Ns + "\" other=\"1\"/>")]
    [Arguments("<null xmlns=\"" + Ns + "\" escaped=\"true\"/>")]
    [Arguments("<string xmlns=\"" + Ns + "\"><null/></string>")]
    [Arguments("<number xmlns=\"" + Ns + "\">abc</number>")]
    [Arguments("<number xmlns=\"" + Ns + "\">NaN</number>")]
    [Arguments("<number xmlns=\"" + Ns + "\">INF</number>")]
    [Arguments("<number xmlns=\"" + Ns + "\"></number>")]
    [Arguments("<boolean xmlns=\"" + Ns + "\">yes</boolean>")]
    [Arguments("<string xmlns=\"" + Ns + "\" escaped=\"maybe\">x</string>")]
    [Arguments("<array xmlns=\"" + Ns + "\">text</array>")]
    [Arguments("<map xmlns=\"" + Ns + "\">text</map>")]
    [Arguments("<map xmlns=\"" + Ns + "\"><null/></map>")]
    [Arguments("<map xmlns=\"" + Ns + "\"><null key=\"a\"/><null key=\"a\"/></map>")]
    [Arguments("<map xmlns=\"" + Ns + "\"><null key=\"a\" escaped-key=\"x\"/></map>")]
    [Arguments("<null xmlns=\"" + Ns + "\"/><!-- --><x/>")]
    public async Task XmlToJson_WithAnInvalidRepresentation_RaisesFOJS0006(
        string xml,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(xml);

        // A fragment with several top-level elements cannot be parsed as a document, so the last case wraps it.
        var expression = xml.EndsWith("<x/>", StringComparison.Ordinal)
            ? $"fn:xml-to-json(fn:parse-xml-fragment('{xml}'))"
            : $"fn:xml-to-json(fn:parse-xml('{xml}'))";

        await Assert.That(Run(expression)).IsEqualTo("error:FOJS0006");
    }

    [Test]
    public async Task XmlToJson_WithANonElementNode_RaisesFOJS0006(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run("fn:xml-to-json(fn:parse-xml('<a/>')/*/text())")).IsEqualTo("()");
        await Assert.That(Run("fn:xml-to-json(fn:parse-xml('<a x=\"1\"/>')/*/@x)")).IsEqualTo("error:FOJS0006");
        await Assert.That(Run("fn:xml-to-json(fn:parse-xml('<a/>'), map { 'indent': 1 })")).IsEqualTo("error:XPTY0004");
        await Assert.That(Run("fn:xml-to-json(fn:parse-xml('<a/>'), 1)")).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task JsonToXmlAndXmlToJson_AreUnknownBeforeXPath31(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(DocumentsHarness.TryResolve("json-to-xml", 1, out _, XPathVersion.V30)).IsFalse();
        await Assert.That(DocumentsHarness.TryResolve("json-to-xml", 2, out _, XPathVersion.V31)).IsTrue();
        await Assert.That(DocumentsHarness.TryResolve("xml-to-json", 1, out _, XPathVersion.V30)).IsFalse();
        await Assert.That(DocumentsHarness.TryResolve("xml-to-json", 2, out _, XPathVersion.V31)).IsTrue();
    }

    [Test]
    [Arguments("-0", "-0")]
    [Arguments(" -0.0 ", "-0")]
    [Arguments("0.6822871999174", "0.6822871999174")]
    public async Task XmlToJson_Number_KeepsTheSignOfZeroAndTheExactValue(
        string text,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run($"fn:xml-to-json(fn:parse-xml('<number xmlns=\"{Ns}\">{text}</number>'))"))
            .IsEqualTo($"string:{expected}");
    }
}
