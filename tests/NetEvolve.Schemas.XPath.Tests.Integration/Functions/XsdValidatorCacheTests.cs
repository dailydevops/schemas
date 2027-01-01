namespace NetEvolve.Schemas.XPath.Tests.Integration.Functions;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// The schema that <c>fn:xsd-validator</c> assembles from options is reused for identical calls of one validator, so that the process-wide type registry
/// stays bounded (#3727), and only then: never across validators, never when a resolver took part, and never with another option that shapes the schema.
/// </summary>
// The tests run one after the other because one of them reads the process-wide count of the type registry.
[NotInParallel]
public class XsdValidatorCacheTests
{
    private const string Xs = "xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";

    private static readonly string Narrow = Imported(9);
    private static readonly string Wide = Imported(99);

    private static readonly IXsdValidator Built = SchemaValidator
        .ForXsd()
        .AddSchema(Narrow.AsMemory(), "file:///imported.xsd")
        .Build();

    private static readonly IXPathSchemaProvider StaticProvider = Built.ToXPathSchemaProvider();

    private const string Other =
        $"<xs:schema {Xs} targetNamespace=\"urn:o\"><xs:element name=\"o\" type=\"xs:string\"/></xs:schema>";

    private static string Imported(int max) =>
        $"<xs:schema {Xs} targetNamespace=\"urn:t\" xmlns=\"urn:t\" elementFormDefault=\"qualified\">"
        + $"<xs:simpleType name=\"small\"><xs:restriction base=\"xs:int\"><xs:maxInclusive value=\"{max}\"/></xs:restriction></xs:simpleType>"
        + "<xs:element name=\"item\"><xs:complexType><xs:sequence><xs:element name=\"qty\" type=\"small\"/></xs:sequence></xs:complexType></xs:element>"
        + "</xs:schema>";

    private static IXPathDocumentValidator Host(string imported) =>
        SchemaValidator
            .ForXsd()
            .AddSchema(imported.AsMemory(), "file:///imported.xsd")
            .Build()
            .ToXPathDocumentValidator();

    private static string Quote(string text) => text.Replace("'", "''", StringComparison.Ordinal);

    private static string Call(string options, int qty) =>
        $"xsd-validator({{ {options} }})(parse-xml('<item xmlns=\"urn:t\"><qty>{qty}</qty></item>')/*)?is-valid";

    private static string Eval(
        string expression,
        IXPathDocumentValidator validator,
        IXPathResourceResolver? resolver = null
    )
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("t", "urn:t")
            .WithSchemaProvider(StaticProvider)
            .Build();
        var compiled = XPathExpression.TryCompile(expression, statics, XPathEngine.AllSlots);
        if (!compiled.Success)
        {
            return compiled.Diagnostic.QName.LocalName;
        }

        try
        {
            using var context = new XPathEvaluationContext();
            context.Host.DocumentValidator = validator;
            context.ResourceResolver = resolver;
            var value = compiled.Expression!.Evaluate(context);
            return value[0].TryGetBoolean(out var flag) ? (flag ? "true" : "false") : "other";
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    [Test]
    public async Task RepeatedIdenticalCalls_OfOneValidator_DoNotGrowTheTypeRegistry(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var validator = Built.ToXPathDocumentValidator();
        var call =
            $"let $r := xsd-validator({{ 'schema': parse-xml('{Quote(Other)}')/* }})(parse-xml('<item xmlns=\"urn:t\"><qty>5</qty></item>')/*) "
            + "return $r?is-valid and $r?typed-node/t:qty/data(.) = 5";

        await Assert.That(Eval(call, validator)).IsEqualTo("true");
        var before = XdmUserTypes.RegisteredCount;
        for (var i = 0; i < 25; i++)
        {
            await Assert.That(Eval(call, validator)).IsEqualTo("true");
        }

        await Assert.That(XdmUserTypes.RegisteredCount).IsEqualTo(before);
    }

    [Test]
    public async Task OptionsThatShapeTheSchema_GiveTheirOwnSchema(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var validator = Host(Narrow);
        var other = $"'schema': parse-xml('{Quote(Other)}')/*";

        // The same extra schema with and without the imported one, and for another version, is never one cached schema.
        await Assert.That(Eval(Call(other, 5), validator)).IsEqualTo("true");
        await Assert.That(Eval(Call(other + ", 'use-imported-schema': false()", 5), validator)).IsEqualTo("false");
        await Assert.That(Eval(Call(other, 5), validator)).IsEqualTo("true");
        await Assert.That(Eval(Call(other + ", 'xsd-version': 1.1", 5), validator)).IsEqualTo("true");
    }

    [Test]
    public async Task SameOptions_OnAnotherValidator_NeverShareASchema(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var narrow = Host(Narrow);
        var wide = Host(Wide);
        var call = Call($"'schema': parse-xml('{Quote(Other)}')/*", 50);

        await Assert.That(Eval(call, narrow)).IsEqualTo("false");
        await Assert.That(Eval(call, wide)).IsEqualTo("true");
        await Assert.That(Eval(call, narrow)).IsEqualTo("false");
        await Assert.That(Eval(call, wide)).IsEqualTo("true");
    }

    [Test]
    public async Task ASchemaThatNeededTheResolver_IsNotServedFromTheCache(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var include =
            $"<xs:schema {Xs} targetNamespace=\"urn:o\"><xs:element name=\"inc\" type=\"xs:string\"/></xs:schema>";
        var main =
            $"<xs:schema {Xs} targetNamespace=\"urn:o\"><xs:include schemaLocation=\"http://example.test/inc.xsd\"/></xs:schema>";
        var allowing = new MapResolver(new Dictionary<string, string> { ["http://example.test/inc.xsd"] = include });
        var refusing = new MapResolver([]);
        var probe =
            $"xsd-validator({{ 'schema': parse-xml('{Quote(main)}')/*, 'trust-external': true(), 'use-imported-schema': false() }})"
            + "(parse-xml('<inc xmlns=\"urn:o\">x</inc>')/*)?is-valid";

        // What a validator that never saw the allowing resolver answers to the refusing one.
        var expected = Eval(probe, Host(Narrow), refusing);
        var first = Eval(probe, Host(Narrow), allowing);
        await Assert.That(first).IsEqualTo("true");

        var shared = Host(Narrow);
        await Assert.That(Eval(probe, shared, allowing)).IsEqualTo("true");
        await Assert.That(Eval(probe, shared, refusing)).IsEqualTo(expected);
        await Assert.That(expected).IsNotEqualTo("true");
    }

    [Test]
    public async Task ASchemaLocation_IsRequestedFromTheResolverOnEveryCall(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var validator = Host(Narrow);
        var resolver = new MapResolver(new Dictionary<string, string> { ["http://example.test/o.xsd"] = Other });
        var refusing = new MapResolver([]);
        var call = Call("'schema-location': xs:anyURI('http://example.test/o.xsd')", 5);

        await Assert.That(Eval(call, validator, resolver)).IsEqualTo("true");
        await Assert.That(Eval(call, validator, resolver)).IsEqualTo("true");
        await Assert.That(resolver.Requests.Count).IsEqualTo(2);
        await Assert.That(Eval(call, validator, refusing)).IsEqualTo("FODC0015");
        await Assert.That(Eval(call, validator, null)).IsEqualTo("FODC0015");
    }

    private sealed class MapResolver(Dictionary<string, string> documents) : IXPathResourceResolver
    {
        public List<string> Requests { get; } = [];

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = request.ResolvedUri ?? request.Reference;
            Requests.Add(key);
            return documents.TryGetValue(key, out var text)
                ? ResourceResult.Found(Encoding.UTF8.GetBytes(text), key)
                : ResourceResult.NotFound();
        }
    }
}
