namespace NetEvolve.Schemas.Xsd.Tests.Unit.XPathSchema;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Pins strict <c>xsd-validation</c> of a document load against a compiled XSD (#3145, slice 2).</summary>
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

    private static XPathValidatedDocument? Validate(
        string xml,
        XPathDocumentLoadOptions? options = null,
        IXsdValidator? validator = null
    ) =>
        (validator ?? Validator)
            .ToXPathDocumentValidator()
            .Validate(
                XmlDocumentLoader.Load(xml.AsSpan(), null, new Uri("http://example.test/doc.xml")),
                options ?? Strict,
                null,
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
    public async Task Validate_AModeThatIsNotSupportedYet_RaisesFODC0009()
    {
        var lax = Assert.Throws<XPathException>(() =>
            Validate("<root/>", XPathDocumentLoadOptions.Default.WithXsdValidation(XPathSchemaValidation.Lax))
        );
        var hints = Assert.Throws<XPathException>(() => Validate("<root/>", Strict.WithUseXsiSchemaLocation(true)));

        await Assert.That(lax.Diagnostic.Code).IsEqualTo("FODC0009");
        await Assert.That(hints.Diagnostic.Code).IsEqualTo("FODC0009");
    }

    [Test]
    public async Task Validate_WithHintsConfiguredOnTheBuilder_AsksNoResolver(CancellationToken cancellationToken)
    {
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

    private sealed class CountingResolver : IResourceResolver
    {
        internal int Calls { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            return ResourceResult.NotFound("not found");
        }
    }
}
