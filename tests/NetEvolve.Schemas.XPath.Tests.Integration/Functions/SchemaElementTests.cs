namespace NetEvolve.Schemas.XPath.Tests.Integration.Functions;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.Xsd;

/// <summary><c>schema-element()</c> against the declarations of a compiled XSD and the annotations of a validated load (#3473).</summary>
public class SchemaElementTests
{
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="bib" type="bibType"/>
          <xs:complexType name="bibType">
            <xs:sequence><xs:element ref="book" maxOccurs="unbounded"/></xs:sequence>
          </xs:complexType>
          <xs:element name="book" type="bookType"/>
          <xs:element name="novel" type="novelType" substitutionGroup="book"/>
          <xs:element name="p">
            <xs:simpleType><xs:restriction base="xs:integer"/></xs:simpleType>
          </xs:element>
          <xs:element name="l">
            <xs:simpleType><xs:list itemType="xs:integer"/></xs:simpleType>
          </xs:element>
          <xs:complexType name="bookType">
            <xs:sequence><xs:element name="title" type="xs:string"/></xs:sequence>
          </xs:complexType>
          <xs:complexType name="novelType">
            <xs:complexContent><xs:extension base="bookType"/></xs:complexContent>
          </xs:complexType>
        </xs:schema>
        """;

    private const string Document = "'<bib><book><title>a</title></book><novel><title>b</title></novel></bib>'";

    private static readonly IXsdValidator Validator = SchemaValidator
        .ForXsd()
        .AddSchema(Schema.AsMemory(), "file:///bib.xsd")
        .Build();

    private static string Evaluate(string expression, XPathVersion version)
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithSchemaProvider(Validator.ToXPathSchemaProvider())
            .Build();
        using var context = new XPathEvaluationContext();
        context.Host.DocumentValidator = Validator.ToXPathDocumentValidator();

        var compiled = XPathExpression.TryCompile(expression, statics, XPathEngine.AllSlots);
        if (!compiled.Success)
        {
            return compiled.Diagnostic.QName.LocalName;
        }

        return compiled.Expression!.Evaluate(context)[0].TryGetString(out var text) ? text! : string.Empty;
    }

    [Test]
    [Arguments("strict", "2")]
    [Arguments("lax", "2")]
    [Arguments("type Q{}bibType", "2")]
    [Arguments("skip", "0")]
    public async Task SchemaElement_MatchesTheElementsThatValidationAnnotated(string mode, string count)
    {
        var expression =
            $"string(count(parse-xml({Document}, map{{'xsd-validation':'{mode}'}})//schema-element(book)))";

        await Assert.That(Evaluate(expression, XPathVersion.V40)).IsEqualTo(count);
    }

    [Test]
    [Arguments("p", "strict", "1")]
    [Arguments("p", "skip", "0")]
    [Arguments("l", "strict", "1")]
    [Arguments("l", "skip", "0")]
    public async Task SchemaElement_OfAnAnonymousSimpleType_NeedsAValidatedElement(
        string name,
        string mode,
        string count
    )
    {
        var expression =
            $"string(count(parse-xml('<{name}>1</{name}>', map{{'xsd-validation':'{mode}'}})/schema-element({name})))";

        await Assert.That(Evaluate(expression, XPathVersion.V40)).IsEqualTo(count);
    }

    [Test]
    public async Task SchemaElement_InVersion31_StaysUndeclared() =>
        await Assert.That(Evaluate("/schema-element(book)", XPathVersion.V31)).IsEqualTo("XPST0008");
}
