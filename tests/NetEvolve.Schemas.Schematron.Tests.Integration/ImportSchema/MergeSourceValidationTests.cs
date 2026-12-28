namespace NetEvolve.Schemas.Schematron.Tests.Integration.ImportSchema;

using System.Text;
using NetEvolve.Schemas.Testing.Fakes;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// <c>validation</c> on <c>xsl:merge-source</c> (#3231): the schema of <c>xsl:import-schema</c> validates the documents that
/// <c>for-each-source</c> loads.
/// </summary>
public class MergeSourceValidationTests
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
        string test = "string-join(f:merge(), ',') = '1,3'",
        string sources = "'a.xml'",
        string action = "string(current-merge-key())",
        string forEach = null!
    )
    {
        var schema = $$"""
            <schema xmlns="http://purl.oclc.org/dsdl/schematron" queryBinding="{{binding}}" schematronEdition="2025"
                    xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:f="urn:f" xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:err="http://www.w3.org/2005/xqt-errors">
              <ns prefix="f" uri="urn:f"/>
              <ns prefix="xs" uri="http://www.w3.org/2001/XMLSchema"/>
              <ns prefix="err" uri="http://www.w3.org/2005/xqt-errors"/>
              {{declarations}}
              <xsl:function name="f:merge">
                <xsl:try>
                  <xsl:merge>
                    <xsl:merge-source {{forEach
                ?? $"for-each-source=\"{sources}\""}} {{attributes}} select="list/i"><xsl:merge-key select="xs:integer(.)" data-type="number"/></xsl:merge-source>
                    <xsl:merge-action><xsl:sequence select="{{action}}"/></xsl:merge-action>
                  </xsl:merge>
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

    private static bool IsValid(SchematronValidatorBuilder builder, string first, string? second = null)
    {
        var files = new InMemoryResourceResolver()
            .Add("file:///list.xsd", Encoding.UTF8.GetBytes(List))
            .Add("file:///a.xml", Encoding.UTF8.GetBytes(first));
        if (second is not null)
        {
            files = files.Add("file:///b.xml", Encoding.UTF8.GetBytes(second));
        }

        return builder.WithResolver(files).Build().Validate("<a/>".AsSpan(), "file:///doc.xml").IsValid;
    }

    [Test]
    [Arguments("validation=\"strict\"", "<list><i>1</i><i>3</i></list>", "string-join(f:merge(), ',') = '1,3'")]
    [Arguments("validation=\"lax\"", "<list><i>1</i><i>3</i></list>", "string-join(f:merge(), ',') = '1,3'")]
    [Arguments("validation=\"strict\"", "<list><i>x</i></list>", "f:merge() = 'XTTE1510'")]
    [Arguments("validation=\"lax\"", "<list><i>x</i></list>", "f:merge() = 'XTTE1515'")]
    [Arguments("validation=\"strict\"", "<other/>", "f:merge() = 'XTTE1510'")]
    [Arguments("validation=\"lax\"", "<other/>", "empty(f:merge())")]
    [Arguments("validation=\"preserve\"", "<list><i>1</i><i>3</i><j/></list>", "string-join(f:merge(), ',') = '1,3'")]
    [Arguments("validation=\"strip\"", "<list><i>1</i><i>3</i><j/></list>", "string-join(f:merge(), ',') = '1,3'")]
    public async Task Validation_AssessesTheLoadedDocument(string attributes, string list, string test) =>
        await Assert.That(IsValid(Builder(attributes, test: test), list)).IsTrue().Because(test);

    [Test]
    public async Task Validation_Strict_TypesTheNodes() =>
        await Assert
            .That(
                IsValid(
                    Builder(
                        "validation=\"strict\"",
                        test: "string-join(f:merge(), ',') = 'true,true'",
                        action: "string(data(current-merge-group()[1]) instance of xs:integer)"
                    ),
                    "<list><i>1</i><i>3</i></list>"
                )
            )
            .IsTrue();

    [Test]
    public async Task Validation_Strip_LeavesTheNodesUntyped() =>
        await Assert
            .That(
                IsValid(
                    Builder(
                        "validation=\"strip\"",
                        test: "string-join(f:merge(), ',') = 'true'",
                        action: "string(data(current-merge-group()[1]) instance of xs:untypedAtomic)"
                    ),
                    "<list><i>1</i></list>"
                )
            )
            .IsTrue();

    [Test]
    public async Task Validation_AnInvalidDocumentAmongSeveral_IsTheTypeError() =>
        await Assert
            .That(
                IsValid(
                    Builder("validation=\"strict\"", test: "f:merge() = 'XTTE1510'", sources: "'a.xml', 'b.xml'"),
                    "<list><i>1</i></list>",
                    "<list><i>x</i></list>"
                )
            )
            .IsTrue();

    [Test]
    public async Task Validation_SeveralValidDocuments_AreMerged() =>
        await Assert
            .That(
                IsValid(
                    Builder(
                        "validation=\"strict\"",
                        test: "string-join(f:merge(), ',') = '1,2,3,4'",
                        sources: "'a.xml', 'b.xml'"
                    ),
                    "<list><i>1</i><i>3</i></list>",
                    "<list><i>2</i><i>4</i></list>"
                )
            )
            .IsTrue();

    [Test]
    public async Task Validation_ErrorOfTheSourceExpression_KeepsItsOwnCode() =>
        await Assert
            .That(
                IsValid(
                    Builder("validation=\"strict\"", test: "f:merge() = 'FOER0000'", sources: "error()"),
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
    [Arguments("type=\"xs:string\"", Import, "xslt4")]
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
    [Arguments("validation=\"strip\"")]
    [Arguments("validation=\"strict\"")]
    public async Task Validation_WithoutForEachSource_FailsTheBuild(string attributes)
    {
        var builder = Builder(attributes, forEach: "for-each-item=\"1\"");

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
