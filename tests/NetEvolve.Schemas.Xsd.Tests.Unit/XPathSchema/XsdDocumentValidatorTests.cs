namespace NetEvolve.Schemas.Xsd.Tests.Unit.XPathSchema;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Pins <c>xsd-validation</c> and the schema location hints of a document load against a compiled XSD (#3145).</summary>
public class XsdDocumentValidatorTests
{
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="Percent">
            <xs:restriction base="xs:integer"><xs:maxInclusive value="100"/></xs:restriction>
          </xs:simpleType>
          <xs:element name="root">
            <xs:complexType>
              <xs:sequence><xs:element name="n" type="Percent"/></xs:sequence>
              <xs:attribute name="unit" type="xs:string" default="pct"/>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private static readonly IXsdValidator Validator = SchemaValidator
        .ForXsd()
        .AddSchema(Schema.AsMemory(), "file:///s.xsd")
        .Build();

    private static readonly XPathDocumentLoadOptions Strict = XPathDocumentLoadOptions.Default.WithXsdValidation(
        XPathSchemaValidation.Strict
    );

    private const string Hinted =
        "<root xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance' "
        + "xsi:noNamespaceSchemaLocation='http://example.test/hinted.xsd'>";

    private static readonly XPathDocumentLoadOptions Lax = XPathDocumentLoadOptions.Default.WithXsdValidation(
        XPathSchemaValidation.Lax
    );

    private static XPathValidatedDocument? Validate(
        string xml,
        XPathDocumentLoadOptions? options = null,
        IXsdValidator? validator = null,
        IResourceResolver? hints = null
    ) =>
        (validator ?? Validator)
            .ToXPathDocumentValidator()
            .Validate(
                XmlDocumentLoader.Load(xml.AsSpan(), null, new Uri("http://example.test/doc.xml")),
                options ?? Strict,
                hints,
                CancellationToken.None
            );

    [Test]
    [Arguments("data(/root/n) instance of xs:integer")]
    [Arguments("/root/n instance of element(*, Percent)")]
    [Arguments("/root/@unit = 'pct'")]
    public async Task Validate_AValidDocument_IsTypedAndDefaulted(string expression)
    {
        var validated = Validate("<root><n>7</n></root>");
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithSchemaProvider(Validator.ToXPathSchemaProvider())
            .Build();
        using var context = new XPathEvaluationContext { TypedDocument = validated!.Types };
        context.SetContextItem(XdmItem.FromNode(new XPathNode(validated.Document.Document)));

        var value = XPathExpression.Compile(expression, statics).Evaluate(context);

        await Assert.That(value[0].TryGetBoolean(out var result) && result).IsTrue();
    }

    [Test]
    [Arguments("<root><n>101</n></root>")]
    [Arguments("<other/>")]
    public async Task Validate_AnInvalidDocument_ReturnsNull(string xml) => await Assert.That(Validate(xml)).IsNull();

    [Test]
    [Arguments("<other/>", true)]
    [Arguments("<root><n>7</n></root>", true)]
    [Arguments("<root><n>101</n></root>", false)]
    [Arguments("<other><root><n>101</n></root></other>", false)]
    public async Task Validate_Lax_AcceptsAnUndeclaredRootAndAssessesWhatIsDeclared(string xml, bool valid) =>
        await Assert.That(Validate(xml, Lax) is not null).IsEqualTo(valid);

    [Test]
    public async Task Validate_Lax_LeavesTheValidatorStrict(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator
            .ForXsd()
            .AddSchema(Schema.AsMemory(), "file:///s.xsd")
            .BuildAsync(cancellationToken);

        _ = Validate("<other/>", Lax, validator);

        await Assert.That(Validate("<other/>", validator: validator)).IsNull();
        await Assert.That(validator.Validate("<other/>".AsSpan(), null, cancellationToken).IsValid).IsFalse();
    }

    [Test]
    [Arguments("<root><n>7</n></root>", true)]
    [Arguments("<root><n>101</n></root>", false)]
    public async Task Validate_WithHintsAndNoSchema_AssessesAgainstTheHintedSchema(
        string xml,
        bool valid,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(xml);
        var resolver = new CountingResolver(Schema);

        var validated = Validate(
            xml.Replace("<root>", Hinted, StringComparison.Ordinal),
            Strict.WithUseXsiSchemaLocation(true),
            await SchemaValidator.ForXsd().BuildAsync(cancellationToken),
            resolver
        );

        await Assert.That(validated is not null).IsEqualTo(valid);
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task Validate_WithHints_TypesTheNodesOfTheHintedSchema(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validated = Validate(
            Hinted + "<n>7</n></root>",
            Strict.WithUseXsiSchemaLocation(true),
            await SchemaValidator.ForXsd().BuildAsync(cancellationToken),
            new CountingResolver(Schema)
        );
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .Build();
        using var context = new XPathEvaluationContext { TypedDocument = validated!.Types };
        context.SetContextItem(XdmItem.FromNode(new XPathNode(validated.Document.Document)));

        var value = XPathExpression.Compile("data(/root/n) instance of xs:integer", statics).Evaluate(context);

        await Assert.That(value[0].TryGetBoolean(out var result) && result).IsTrue();
    }

    [Test]
    [Arguments(null)]
    [Arguments("<not-a-schema")]
    [Arguments("<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema' targetNamespace='urn:other'/>")]
    public async Task Validate_WithAnUnusableHint_ReturnsNull(string? hinted, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator
            .ForXsd()
            .WithSystemXmlSchemaCompatibility(XsdSystemXmlSchemaDeviations.AcceptMalformedSchemaLocationHint)
            .BuildAsync(cancellationToken);

        var validated = Validate(
            Hinted + "<n>7</n></root>",
            Lax.WithUseXsiSchemaLocation(true),
            validator,
            new CountingResolver(hinted)
        );

        await Assert.That(validated).IsNull();
    }

    [Test]
    public async Task Validate_WithARefusedHint_ReturnsNull(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validated = Validate(
            Hinted + "<n>7</n></root>",
            Strict.WithUseXsiSchemaLocation(true),
            hints: DenyAllResourceResolver.Instance,
            validator: await SchemaValidator.ForXsd().BuildAsync(cancellationToken)
        );

        await Assert.That(validated).IsNull();
    }

    [Test]
    public async Task Validate_WithHintsConfiguredOnTheBuilder_AsksNoResolver(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        cancellationToken.ThrowIfCancellationRequested();
        var resolver = new CountingResolver();
        var validator = await SchemaValidator
            .ForXsd()
            .WithResolver(resolver)
            .WithSchemaLocationHints(true)
            .AddSchema(Schema.AsMemory(), "file:///s.xsd")
            .BuildAsync(cancellationToken);

        var validated = Validate(
            "<root xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance' "
                + "xsi:noNamespaceSchemaLocation='http://example.test/other.xsd'><n>7</n></root>",
            validator: validator
        );

        await Assert.That(validated).IsNotNull();
        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task ToXPathDocumentValidator_Null_Throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => ((IXsdValidator)null!).ToXPathDocumentValidator());

        await Assert.That(exception.ParamName).IsEqualTo("validator");
    }

    private sealed class CountingResolver(string? schema = null) : IResourceResolver
    {
        internal int Calls { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            return schema is null
                ? ResourceResult.NotFound("not found")
                : ResourceResult.Found(System.Text.Encoding.UTF8.GetBytes(schema), request.ResolvedUri);
        }
    }
}
