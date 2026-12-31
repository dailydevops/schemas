namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt4;

using System.Text;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// <c>fn:xsd-validator</c> with a schema given as an element, in a query of XQuery 4.0 (Functions and Operators 4.0, the examples
/// <c>fo-test-fn-xsd-validator-001</c> and <c>-002</c>): the schema is read from the constructed element, and a document that the schema refers to is
/// requested from the resolver of the host only with <c>trust-external</c> (#3594).
/// </summary>
public class XsdValidatorSchemaElementTests
{
    private const string Distance = "<xs:schema><xs:element name=\"distance\" type=\"xs:decimal\"/></xs:schema>";

    private static (string Value, string Code) Run(string query, IXPathResourceResolver? resolver = null)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V40);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        context.Host.DocumentValidator = SchemaValidator.ForXsd().Build().ToXPathDocumentValidator();
        try
        {
            var result = compiled.Program!.Evaluate(context);
            var parts = new string[result.Count];
            for (var i = 0; i < parts.Length; i++)
            {
                parts[i] = result[i].TryGetBoolean(out var flag) ? (flag ? "true" : "false") : result[i].ToString()!;
            }

            return (string.Join(' ', parts), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    [Test]
    public async Task Validator_FromASchemaElement_ValidatesNodes()
    {
        var query = $$"""
            let $schema := {{Distance}}
            let $validator := xsd-validator({ 'schema': $schema })
            return (
              $validator(<distance>8.5</distance>)?is-valid,
              $validator(<distance>8.5km</distance>)?is-valid
            )
            """;

        await Assert.That(Run(query)).IsEqualTo(("true false", string.Empty));
    }

    [Test]
    public async Task Validator_FromASchemaElement_ReturnsTheTypedNode()
    {
        var query = $$"""
            let $validator := xsd-validator({ 'schema': {{Distance}} })
            let $typed-result := $validator(<distance>8.5</distance>)?typed-node
            return data($typed-result) instance of xs:decimal
            """;

        await Assert.That(Run(query)).IsEqualTo(("true", string.Empty));
    }

    [Test]
    public async Task Validator_FromSeveralSchemaElements_UsesAllOfThem()
    {
        var query = $$"""
            let $validator := xsd-validator({ 'schema': ({{Distance}}, <xs:schema><xs:element name="weight" type="xs:int"/></xs:schema>) })
            return ($validator(<distance>1.5</distance>)?is-valid, $validator(<weight>2</weight>)?is-valid, $validator(<weight>2.5</weight>)?is-valid)
            """;

        await Assert.That(Run(query)).IsEqualTo(("true true false", string.Empty));
    }

    [Test]
    public async Task SchemaElement_ThatIsNoXsSchema_IsATypeError() =>
        await Assert.That(Run("xsd-validator({ 'schema': <a/> })").Code).IsEqualTo("XPTY0004");

    [Test]
    public async Task SchemaElement_WithAnInclude_RequestsNothingWithoutTrustExternal()
    {
        var resolver = new Recorder();
        var query = """
            let $validator := xsd-validator({ 'schema':
              <xs:schema>
                <xs:include schemaLocation="http://example.test/inc.xsd"/>
                <xs:import namespace="urn:other" schemaLocation="http://example.test/other.xsd"/>
                <xs:element name="a" type="xs:string"/>
              </xs:schema> })
            return $validator(<a>x</a>)?is-valid
            """;

        _ = Run(query, resolver);

        await Assert.That(resolver.Requests).IsEmpty();
    }

    [Test]
    public async Task SchemaElement_WithAnInclude_RequestsTheDocumentWithTrustExternal()
    {
        var resolver = new Recorder();
        resolver.Documents["http://example.test/inc.xsd"] =
            "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"><xs:element name=\"b\" type=\"xs:string\"/></xs:schema>";
        var query = """
            let $validator := xsd-validator({ 'trust-external': true(), 'schema':
              <xs:schema>
                <xs:include schemaLocation="http://example.test/inc.xsd"/>
                <xs:element name="a" type="xs:string"/>
              </xs:schema> })
            return ($validator(<a>x</a>)?is-valid, $validator(<b>y</b>)?is-valid)
            """;

        var result = Run(query, resolver);

        await Assert.That(result).IsEqualTo(("true true", string.Empty));
        await Assert.That(resolver.Requests).Contains("http://example.test/inc.xsd");
    }

    private sealed class Recorder : IXPathResourceResolver
    {
        public List<string> Requests { get; } = [];

        public Dictionary<string, string> Documents { get; } = new(StringComparer.Ordinal);

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = request.ResolvedUri ?? request.Reference;
            Requests.Add(key);
            return Documents.TryGetValue(key, out var text)
                ? ResourceResult.Found(Encoding.UTF8.GetBytes(text), key)
                : ResourceResult.NotFound();
        }
    }
}
