namespace NetEvolve.Schemas.Schematron.Tests.Integration.ImportSchema;

using System.Text;
using NetEvolve.Schemas.Testing.Fakes;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// <c>validation</c> on <c>xsl:source-document</c> (#3145): the schema of <c>xsl:import-schema</c> validates the loaded document.
/// </summary>
public class SourceDocumentValidationTests
{
    private const string List = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="list">
            <xs:complexType><xs:sequence><xs:element name="i" type="xs:integer" maxOccurs="unbounded"/></xs:sequence></xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string Import = "<xsl:import-schema schema-location=\"list.xsd\"/>";

    private static SchematronValidatorBuilder Builder(
        string attributes,
        string declarations = Import,
        string binding = "xslt4",
        string test = "f:load() = '4'",
        string select = "string(sum(list/i))",
        string? body = null
    )
    {
        var schema = $$"""
            <schema xmlns="http://purl.oclc.org/dsdl/schematron" queryBinding="{{binding}}" schematronEdition="2025"
                    xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:f="urn:f" xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:err="http://www.w3.org/2005/xqt-errors">
              <ns prefix="f" uri="urn:f"/>
              <ns prefix="xs" uri="http://www.w3.org/2001/XMLSchema"/>
              <ns prefix="err" uri="http://www.w3.org/2005/xqt-errors"/>
              {{declarations}}
              <xsl:function name="f:load">
                <xsl:try>
                  <xsl:source-document href="list.xml" {{attributes}}>{{body
                ?? $"<xsl:sequence select=\"{select}\"/>"}}</xsl:source-document>
                  <xsl:catch errors="*" select="local-name-from-QName($err:code)"/>
                </xsl:try>
              </xsl:function>
              <pattern id="p"><rule context="a"><assert test="{{test}}">Failed.</assert></rule></pattern>
            </schema>
            """;
        return SchemaValidator
            .ForSchematron(schema.AsSpan(), "file:///rules.sch")
            .WithSchemaImporter(new XsdSchemaImporter());
    }

    private static bool IsValid(SchematronValidatorBuilder builder, string list)
    {
        var files = new InMemoryResourceResolver()
            .Add("file:///list.xsd", Encoding.UTF8.GetBytes(List))
            .Add("file:///list.xml", Encoding.UTF8.GetBytes(list));
        return builder.WithResolver(files).Build().Validate("<a/>".AsSpan(), "file:///doc.xml").IsValid;
    }

    [Test]
    [Arguments("validation=\"strict\"", "<list><i>1</i><i>3</i></list>", "f:load() = '4'")]
    [Arguments("validation=\"lax\"", "<list><i>1</i><i>3</i></list>", "f:load() = '4'")]
    [Arguments("validation=\"strict\"", "<list><i>x</i></list>", "f:load() = 'XTTE1510'")]
    [Arguments("validation=\"lax\"", "<list><i>x</i></list>", "f:load() = 'XTTE1515'")]
    [Arguments("validation=\"strict\"", "<other/>", "f:load() = 'XTTE1510'")]
    [Arguments("validation=\"lax\"", "<other/>", "f:load() = '0'")]
    [Arguments("validation=\"strict\" strip-space=\"all\"", "<list> <i>4</i> </list>", "f:load() = '4'")]
    [Arguments("validation=\"preserve\"", "<list><i>4</i><j/></list>", "f:load() = '4'")]
    [Arguments("validation=\"strip\"", "<list><i>4</i><j/></list>", "f:load() = '4'")]
    public async Task Validation_AssessesTheLoadedDocument(string attributes, string list, string test) =>
        await Assert.That(IsValid(Builder(attributes, test: test), list)).IsTrue().Because(test);

    [Test]
    public async Task Validation_OfAStreamableSourceDocument_IsNotSkipped()
    {
        const string body = "<xsl:for-each select=\"list/i\"><xsl:sequence select=\"string(.)\"/></xsl:for-each>";
        var builder = Builder("streamable=\"yes\" validation=\"strict\"", test: "f:load() = 'XTTE1510'", body: body);

        await Assert.That(IsValid(builder, "<list><i>x</i></list>")).IsTrue();
    }

    [Test]
    public async Task Validation_Strict_TypesTheNodes() =>
        await Assert
            .That(
                IsValid(
                    Builder(
                        "validation=\"strict\"",
                        test: "f:load() = 'true'",
                        select: "string(data(list/i) instance of xs:integer)"
                    ),
                    "<list><i>1</i></list>"
                )
            )
            .IsTrue();

    [Test]
    [Arguments("validation=\"strict\"", "", "xslt4")]
    [Arguments("validation=\"lax\"", Import + Import, "xslt4")]
    [Arguments("validation=\"strict\"", Import, "xslt3")]
    [Arguments("validation=\"strict\" type=\"xs:string\"", Import, "xslt4")]
    [Arguments("validation=\"other\"", Import, "xslt4")]
    public async Task Validation_WithoutWhatItNeeds_FailsTheBuild(
        string attributes,
        string declarations,
        string binding
    )
    {
        var builder = Builder(attributes, declarations, binding);

        await Assert.That(() => IsValid(builder, "<list/>")).Throws<SchemaCompilationException>();
    }

    [Test]
    public async Task Validation_WithType_IsXTSE1505()
    {
        var builder = Builder("validation=\"strip\" type=\"xs:string\"");

        var failure = await Assert.That(() => IsValid(builder, "<list/>")).Throws<SchemaCompilationException>();

        await Assert.That(failure!.Issues[0].Message).Contains("XTSE1505");
    }
}
