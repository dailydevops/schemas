namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Json;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary><c>fn:parse-json</c> and <c>fn:json-doc</c> (Functions and Operators 3.1, 17.4): JSON text as maps, arrays, and atomic values.</summary>
public class JsonFunctionTests
{
    private const string Uri = "http://example.com/a.json";

    private static string Run(string expression, DocumentsHarness.FakeResolver? resolver = null)
    {
        var compiled = MapFixture.TryCompile(expression, out var diagnostic)
            ?? throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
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
    [Arguments("fn:parse-json(())", "()")]
    [Arguments("fn:parse-json('null')", "()")]
    [Arguments("fn:parse-json('true')", "boolean:True")]
    [Arguments("fn:parse-json(' false ')", "boolean:False")]
    [Arguments("fn:parse-json('1')", "double:1")]
    [Arguments("fn:parse-json('-1.5e1')", "double:-15")]
    [Arguments("fn:parse-json('-0')", "double:-0")]
    [Arguments("fn:parse-json('\"a\"')", "string:a")]
    [Arguments("fn:parse-json('\"\\u0041\\n\\/\"') => string-length()", "integer:3")]
    [Arguments("fn:parse-json('\"\\ud83d\\ude00\"') => string-length()", "integer:1")]
    [Arguments("array:size(fn:parse-json('[]'))", "integer:0")]
    [Arguments("array:size(fn:parse-json('[1, [2, 3], null]'))", "integer:3")]
    [Arguments("array:get(fn:parse-json('[1, \"x\"]'), 2)", "string:x")]
    [Arguments("map:size(fn:parse-json('{}'))", "integer:0")]
    [Arguments(
        "map:get(fn:parse-json('{\"a\": {\"b\": [true]}}'), 'a') => map:get('b') => array:get(1)",
        "boolean:True"
    )]
    [Arguments("map:contains(fn:parse-json('{\"a\": null}'), 'a')", "boolean:True")]
    [Arguments("map:get(fn:parse-json('{\"a\": null}'), 'a')", "()")]
    [Arguments("map:get(fn:parse-json('{\"a\":1,\"a\":2}'), 'a')", "double:1")]
    [Arguments("map:get(fn:parse-json('{\"a\":1,\"a\":2}', map { 'duplicates': 'use-first' }), 'a')", "double:1")]
    [Arguments("map:get(fn:parse-json('{\"a\":1,\"a\":2}', map { 'duplicates': 'use-last' }), 'a')", "double:2")]
    [Arguments("map:get(fn:parse-json('{\"a\":1,}', map { 'liberal': true() }), 'a')", "double:1")]
    [Arguments("array:size(fn:parse-json('[1,2,]', map { 'liberal': true() }))", "integer:2")]
    [Arguments("fn:parse-json('007', map { 'liberal': true() })", "double:7")]
    [Arguments("fn:parse-json('\"\\q\"', map { 'liberal': true() })", "string:q")]
    [Arguments("fn:parse-json('\"\\ud800\"')", "string:\uFFFD")]
    [Arguments("fn:parse-json('\"\\u0000\"')", "string:\uFFFD")]
    [Arguments(
        "fn:parse-json('\"\\ud800\"', map { 'fallback': function($s) { '[' || $s || ']' } })",
        "string:[\\ud800]"
    )]
    [Arguments("fn:parse-json('\"a\\nb\"', map { 'escape': true() })", "string:a\\nb")]
    [Arguments("fn:parse-json('\"a\\\"b\"', map { 'escape': true() })", "string:a\\\"b")]
    [Arguments("fn:parse-json('\"a\\\\b\"', map { 'escape': false() })", "string:a\\b")]
    [Arguments("fn:parse-json('1', map { 'unknown': 'x' })", "double:1")]
    [Arguments("fn:parse-json('1e999')", "double:INF")]
    [Arguments("fn:parse-json('-1e999')", "double:-INF")]
    [Arguments("fn:parse-json('1E+2')", "double:100")]
    [Arguments("fn:parse-json('2e-1')", "double:0.2")]
    [Arguments("fn:parse-json('0.5')", "double:0.5")]
    [Arguments("array:size(fn:parse-json('[\t1\n,\r2]'))", "integer:2")]
    [Arguments("array:size(fn:parse-json('[ ]'))", "integer:0")]
    [Arguments("map:size(fn:parse-json('{ }'))", "integer:0")]
    [Arguments("fn:parse-json('\"a\tb\"', map { 'liberal': true() }) => string-length()", "integer:3")]
    [Arguments("fn:parse-json('\"\\b\\f\\r\\t\"') => string-length()", "integer:4")]
    [Arguments("fn:parse-json('\"\\u00e9\\u00C9\"') => string-length()", "integer:2")]
    [Arguments("fn:parse-json('\"\\u0041\"', map { 'escape': true() })", "string:\\u0041")]
    [Arguments("fn:parse-json('\"\\ud83d\\ude00\"', map { 'escape': true() })", "string:\\ud83d\\ude00")]
    [Arguments("fn:parse-json('\"\\ud800\"', map { 'escape': true() })", "string:\\ud800")]
    [Arguments("fn:parse-json('\"\\udc00\"')", "string:\uFFFD")]
    [Arguments("fn:parse-json('\"\\ud800A\"') => string-length()", "integer:2")]
    [Arguments("fn:parse-json('\"\\ud800\\u0041\"') => string-length()", "integer:2")]
    [Arguments("fn:parse-json('\"\\ud800\\n\"') => string-length()", "integer:2")]
    public async Task ParseJson_ReturnsTheValue(string expression, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("fn:parse-json('')")]
    [Arguments("fn:parse-json('[1,]')")]
    [Arguments("fn:parse-json('{\"a\":1,}')")]
    [Arguments("fn:parse-json('[1 2]')")]
    [Arguments("fn:parse-json('007')")]
    [Arguments("fn:parse-json('+1')")]
    [Arguments("fn:parse-json('1.')")]
    [Arguments("fn:parse-json('.5')")]
    [Arguments("fn:parse-json('NaN')")]
    [Arguments("fn:parse-json('tru')")]
    [Arguments("fn:parse-json('\"a')")]
    [Arguments("fn:parse-json('\"\\q\"')")]
    [Arguments("fn:parse-json('\"\\u12\"')")]
    [Arguments("fn:parse-json('{a:1}')")]
    [Arguments("fn:parse-json('{\"a\" 1}')")]
    [Arguments("fn:parse-json('[1] x')")]
    [Arguments("fn:parse-json('[')")]
    [Arguments("fn:parse-json('{')")]
    [Arguments("fn:parse-json('{\"a\"')")]
    [Arguments("fn:parse-json('{\"a\":')")]
    [Arguments("fn:parse-json('{\"a\":1')")]
    [Arguments("fn:parse-json('{\"a\":1 \"b\":2}')")]
    [Arguments("fn:parse-json('{,}')")]
    [Arguments("fn:parse-json('{\"a\":1,')")]
    [Arguments("fn:parse-json('[1')")]
    [Arguments("fn:parse-json('[1,')")]
    [Arguments("fn:parse-json('[,]')")]
    [Arguments("fn:parse-json('1e')")]
    [Arguments("fn:parse-json('1e+')")]
    [Arguments("fn:parse-json('-')")]
    [Arguments("fn:parse-json('-a')")]
    [Arguments("fn:parse-json('1.e5')")]
    [Arguments("fn:parse-json('\"a	b\"')")]
    [Arguments("fn:parse-json('\"\')")]
    [Arguments("fn:parse-json('\"\00zz\"')")]
    [Arguments("fn:parse-json('t')")]
    [Arguments("fn:parse-json('fals')")]
    [Arguments("fn:parse-json('nul')")]
    [Arguments("fn:parse-json('\"\\')")]
    [Arguments("fn:parse-json('\"\\u00G0\"')")]
    public async Task ParseJson_WithASyntaxError_RaisesFOJS0001(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo("error:FOJS0001");
    }

    [Test]
    [Arguments("fn:parse-json('{\"a\":1,\"a\":2}', map { 'duplicates': 'reject' })", "FOJS0003")]
    [Arguments("fn:parse-json('1', map { 'duplicates': 'bogus' })", "FOJS0005")]
    [Arguments("fn:parse-json('1', map { 'duplicates': 'retain' })", "FOJS0005")]
    [Arguments("fn:parse-json('1', map { 'liberal': 'yes' })", "XPTY0004")]
    [Arguments("fn:parse-json('1', map { 'escape': 1 })", "XPTY0004")]
    [Arguments("fn:parse-json('1', map { 'fallback': 1 })", "XPTY0004")]
    [Arguments("fn:parse-json('1', map { 'fallback': function($a, $b) { $a } })", "XPTY0004")]
    [Arguments("fn:parse-json('1', 1)", "XPTY0004")]
    [Arguments("fn:parse-json('1', map { 'fallback': () })", "XPTY0004")]
    [Arguments("fn:parse-json('1', map { 'duplicates': 1 })", "XPTY0004")]
    [Arguments("fn:parse-json('1', map { 'liberal': () })", "XPTY0004")]
    [Arguments("fn:parse-json('\"\\ud800\"', map { 'fallback': function($s) { 1 } })", "XPTY0004")]
    [Arguments("fn:parse-json('\"\\ud800\"', map { 'fallback': function($s) { ('a', 'b') } })", "XPTY0004")]
    public async Task ParseJson_WithABadOption_RaisesTheError(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo($"error:{code}");
    }

    [Test]
    public async Task ParseJson_NestingBeyondTheRecursionLimit_RaisesAnErrorInsteadOfOverflowing(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var deep = new string('[', 100_000);

        await Assert.That(Run($"fn:parse-json('{deep}')")).StartsWith("error:");
    }

    [Test]
    public async Task ParseJson_IsUnknownBeforeXPath31(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(DocumentsHarness.TryResolve("parse-json", 1, out _, XPathVersion.V30)).IsFalse();
        await Assert.That(DocumentsHarness.TryResolve("parse-json", 1, out _, XPathVersion.V31)).IsTrue();
        await Assert.That(DocumentsHarness.TryResolve("json-doc", 2, out _, XPathVersion.V30)).IsFalse();
        await Assert.That(DocumentsHarness.TryResolve("json-doc", 2, out _, XPathVersion.V31)).IsTrue();
    }

    [Test]
    public async Task JsonDoc_LoadsThroughTheResolver_AndParses(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, "{\"a\": [1, 2]}");

        await Assert.That(Run($"array:size(map:get(fn:json-doc('{Uri}'), 'a'))", resolver)).IsEqualTo("integer:2");
        await Assert
            .That(Run($"map:get(fn:json-doc('{Uri}', map {{ 'liberal': true() }}), 'a') => array:size()", resolver))
            .IsEqualTo("integer:2");
        await Assert.That(Run("fn:json-doc(())", resolver)).IsEqualTo("()");
        await Assert.That(Run("fn:json-doc((), map { })", resolver)).IsEqualTo("()");
        await Assert
            .That(
                Run($"map:get(fn:json-doc('{Uri}', map {{ 'duplicates': 'use-last' }}), 'a') => array:size()", resolver)
            )
            .IsEqualTo("integer:2");
    }

    [Test]
    [Arguments(XPathVersion.V31, "json-doc('a.json')?1")]
    [Arguments(XPathVersion.V31, "json-doc('a.json', map { })?1")]
    [Arguments(XPathVersion.V40, "json-doc('a.json')?1")]
    [Arguments(XPathVersion.V40, "json-doc('a.json', ())?1")]
    [Arguments(XPathVersion.V31, "function-lookup(xs:QName('fn:json-doc'), 1)('a.json')?1")]
    public async Task JsonDoc_RelativeReference_ResolvesAgainstTheStaticBaseUri(
        XPathVersion version,
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add("http://example.com/dir/a.json", "[7]");
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithBaseUri(new Uri("http://example.com/dir/"))
            .Build();
        var compiled = XPathExpression.TryCompile(expression.AsSpan(), statics, XPathHostRequirements.None);
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };

        var result = compiled.Expression!.Evaluate(context);

        _ = result[0].TryGetDouble(out var value);
        await Assert.That(value).IsEqualTo(7d);
    }

    [Test]
    public async Task JsonDoc_DefaultResolver_RaisesFOUT1170(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"fn:json-doc('{Uri}')")).IsEqualTo("error:FOUT1170");
        await Assert
            .That(Run("fn:json-doc('missing.json')", new DocumentsHarness.FakeResolver()))
            .IsEqualTo("error:FOUT1170");
        await Assert.That(Run("fn:json-doc('a b:c')", new DocumentsHarness.FakeResolver())).IsEqualTo("error:FOUT1170");
        await Assert
            .That(Run("fn:json-doc('http://example.com/none.json')", new DocumentsHarness.FakeResolver()))
            .StartsWith("error:FOUT1");
    }

    [Test]
    public async Task JsonDoc_WithInvalidJson_RaisesFOJS0001(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, "[1,");

        await Assert.That(Run($"fn:json-doc('{Uri}')", resolver)).IsEqualTo("error:FOJS0001");
    }

    [Test]
    [Arguments("fn:parse-json('-0')", long.MinValue)]
    [Arguments("fn:parse-json('0')", 0L)]
    [Arguments("fn:parse-json('-0e5')", long.MinValue)]
    [Arguments("fn:parse-json('1e999')", 0x7FF0000000000000L)]
    [Arguments("fn:parse-json('-1e999')", unchecked((long)0xFFF0000000000000UL))]
    [Arguments("fn:parse-json('0.6822871999174')", 0x3FE5D54BF743FD1BL)]
    public async Task ParseJson_Number_HasTheBitPatternOfTheExactValue(
        string expression,
        long bits,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = MapFixture.TryCompile(expression, out _)!;
        using var context = new XPathEvaluationContext();
        var result = compiled.Evaluate(context);

        _ = result[0].TryGetDouble(out var value);

        await Assert.That(BitConverter.DoubleToInt64Bits(value)).IsEqualTo(bits);
    }
}
