namespace NetEvolve.Schemas.XQuery.Tests.Integration.Validate;

using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// The validator that a host hands in for the validate expression serves that expression only (#3521): it must not let a query reach the other readers of a
/// document validator, which load schema documents and documents by themselves.
/// </summary>
public class ValidatorSlotIsolationTests
{
    private const string SchemaText = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:t" xmlns="urn:t" elementFormDefault="qualified">
          <xs:element name="root" type="xs:string"/>
        </xs:schema>
        """;

    private static readonly IXsdValidator Validator = SchemaValidator
        .ForXsd()
        .AddSchema(SchemaText.AsMemory(), "file:///imported.xsd")
        .Build();

    private sealed class RecordingResolver : IXPathResourceResolver
    {
        public int Requests { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests++;
            return ResourceResult.NotFound();
        }
    }

    private static string Run(string query, RecordingResolver resolver, bool optIn)
    {
        var statics = XQueryStaticContext
            .Default.ToBuilder()
            .WithVersion(XQueryVersion.V40)
            .WithSchemaResolver(optIn ? new Schemas() : null)
            .Build();
        var compiled = XQueryExpression.Compile(query, statics);
        using var context = new XQueryEvaluationContext
        {
            SchemaValidator = Validator.ToXPathDocumentValidator(),
            ResourceResolver = resolver,
        };
        try
        {
            _ = compiled.Evaluate(context);
            return string.Empty;
        }
        catch (XQueryException failure)
        {
            return failure.Code;
        }
    }

    private sealed class Schemas : IXQuerySchemaResolver
    {
        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken cancellationToken,
            out string? schemaSource
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            schemaSource = SchemaText;
            return true;
        }
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task XsdValidator_WithASchemaLocation_StaysFODC0009AndLoadsNothing(bool optIn)
    {
        var resolver = new RecordingResolver();

        var code = Run(
            "xsd-validator(map { 'schema-location': 'http://example.invalid/x.xsd', 'trust-external': true() })",
            resolver,
            optIn
        );

        await Assert.That(code).IsEqualTo("FODC0009");
        await Assert.That(resolver.Requests).IsEqualTo(0);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Doc_WithXsdValidation_StaysFODC0009AndLoadsNothing(bool optIn)
    {
        var resolver = new RecordingResolver();

        var code = Run("doc('http://example.invalid/d.xml', map { 'xsd-validation': 'strict' })", resolver, optIn);

        await Assert.That(code).IsEqualTo("FODC0009");
        await Assert.That(resolver.Requests).IsEqualTo(0);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task JsonToXml_WithValidate_StaysFOJS0004(bool optIn)
    {
        var resolver = new RecordingResolver();

        var code = Run("json-to-xml('{\"a\":1}', map { 'validate': true() })", resolver, optIn);

        await Assert.That(code).IsEqualTo("FOJS0004");
        await Assert.That(resolver.Requests).IsEqualTo(0);
    }

    [Test]
    public async Task XsdValidator_WithAnImportedSchema_StaysFODC0009AndLoadsNothing()
    {
        var resolver = new RecordingResolver();

        var code = Run(
            "import schema 'urn:t'; xsd-validator(map { 'schema-location': 'http://example.invalid/x.xsd', 'trust-external': true() })",
            resolver,
            true
        );

        await Assert.That(code).IsEqualTo("FODC0009");
        await Assert.That(resolver.Requests).IsEqualTo(0);
    }
}
