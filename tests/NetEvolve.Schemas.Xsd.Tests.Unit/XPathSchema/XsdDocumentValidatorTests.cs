namespace NetEvolve.Schemas.Xsd.Tests.Unit.XPathSchema;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

/// <summary>Pins strict <c>xsd-validation</c> of <c>fn:doc</c> against a compiled XSD (#3145, slice 2).</summary>
public class XsdDocumentValidatorTests
{
    private const string Uri = "http://example.test/doc.xml";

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

    private static string Run(
        string expression,
        string xml,
        string options = "'xsd-validation': 'strict'",
        IXsdValidator? validator = null
    )
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithSchemaProvider(Validator.ToXPathSchemaProvider())
            .Build();
        var compiled = XPathExpression.TryCompile(
            $"string((for $d in doc('{Uri}', map{{{options}}}) return {expression}))".AsSpan(),
            statics,
            XPathHostRequirements.None
        );
        using var context = new XPathEvaluationContext { ResourceResolver = new OneDocument(xml) };
        context.Host.DocumentValidator = (validator ?? Validator).ToXPathDocumentValidator();
        var outcome = compiled.Expression!.TryEvaluate(context);
        if (outcome.Status != XPathEvaluationStatus.Ok)
        {
            return $"error:{outcome.Diagnostic.Code}";
        }

        _ = outcome.Value[0].TryGetString(out var text);
        return text!;
    }

    [Test]
    [Arguments("data($d/root/n) instance of xs:integer")]
    [Arguments("$d/root/n instance of element(*, Percent)")]
    [Arguments("$d/root/@unit = 'pct'")]
    public async Task Doc_WithAValidDocument_IsTypedAndDefaulted(string expression) =>
        await Assert.That(Run(expression, "<root><n>7</n></root>")).IsEqualTo("true");

    [Test]
    [Arguments("<root><n>101</n></root>")]
    [Arguments("<other/>")]
    public async Task Doc_WithAnInvalidDocument_RaisesFODC0014(string xml) =>
        await Assert.That(Run("1", xml)).IsEqualTo("error:FODC0014");

    [Test]
    [Arguments("'xsd-validation': 'lax'")]
    [Arguments("'xsd-validation': 'strict', 'use-xsi-schema-location': true()")]
    public async Task Doc_WithAModeThatIsNotSupportedYet_RaisesFODC0009(string options) =>
        await Assert.That(Run("1", "<root><n>7</n></root>", options)).IsEqualTo("error:FODC0009");

    [Test]
    public async Task Doc_WithHintsConfiguredOnTheBuilder_AsksNoResolver(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var resolver = new OneDocument("<x/>");
        var validator = await SchemaValidator
            .ForXsd()
            .WithResolver(resolver)
            .WithSchemaLocationHints(true)
            .AddSchema(Schema.AsMemory(), "file:///s.xsd")
            .BuildAsync(cancellationToken);
        const string Xml =
            "<root xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance' "
            + "xsi:noNamespaceSchemaLocation='http://example.test/other.xsd'><n>7</n></root>";

        var result = Run("$d/root/n", Xml, validator: validator);

        await Assert.That(result).IsEqualTo("7");
        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task ToXPathDocumentValidator_Null_Throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => ((IXsdValidator)null!).ToXPathDocumentValidator());

        await Assert.That(exception.ParamName).IsEqualTo("validator");
    }

    private sealed class OneDocument(string xml) : IXPathResourceResolver
    {
        internal int Calls { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            return ResourceResult.Found(Encoding.UTF8.GetBytes(xml), request.ResolvedUri ?? request.Reference);
        }
    }
}
