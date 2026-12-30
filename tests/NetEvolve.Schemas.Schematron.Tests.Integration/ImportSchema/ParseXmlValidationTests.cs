namespace NetEvolve.Schemas.Schematron.Tests.Integration.ImportSchema;

using System.Text;
using NetEvolve.Schemas.Testing.Fakes;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// The <c>xsd-validation</c> option of <c>fn:parse-xml</c> (#3232): the schema of <c>xsl:import-schema</c> validates the parsed string.
/// </summary>
public class ParseXmlValidationTests
{
    private const string List = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:complexType name="listType"><xs:sequence><xs:element name="i" type="xs:integer" maxOccurs="unbounded"/></xs:sequence></xs:complexType>
          <xs:element name="list" type="listType"/>
        </xs:schema>
        """;

    private static bool IsValid(string import, string options, string xml, string select, string expected)
    {
        System.ArgumentNullException.ThrowIfNull(xml);
        var escaped = xml.Replace("<", "&lt;", System.StringComparison.Ordinal);
        var schema = $$"""
            <schema xmlns="http://purl.oclc.org/dsdl/schematron" queryBinding="xslt4" schematronEdition="2025"
                    xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:f="urn:f" xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:err="http://www.w3.org/2005/xqt-errors">
              <ns prefix="f" uri="urn:f"/>
              <ns prefix="xs" uri="http://www.w3.org/2001/XMLSchema"/>
              <ns prefix="err" uri="http://www.w3.org/2005/xqt-errors"/>
              {{import}}
              <xsl:function name="f:parse">
                <xsl:try>
                  <xsl:variable name="d" select="parse-xml('{{escaped}}', map{{{options}}})"/>
                  <xsl:sequence select="{{select}}"/>
                  <xsl:catch errors="*" select="local-name-from-QName($err:code)"/>
                </xsl:try>
              </xsl:function>
              <pattern id="p"><rule context="a"><assert test="f:parse() = '{{expected}}'">Failed.</assert></rule></pattern>
            </schema>
            """;
        var files = new InMemoryResourceResolver().Add("file:///list.xsd", Encoding.UTF8.GetBytes(List));
        return SchemaValidator
            .ForSchematron(schema.AsSpan(), "file:///rules.sch")
            .WithSchemaImporter(new XsdSchemaImporter())
            .WithResolver(files)
            .Build()
            .Validate("<a/>".AsSpan(), "file:///doc.xml")
            .IsValid;
    }

    private const string Import = "<xsl:import-schema schema-location=\"list.xsd\"/>";
    private const string Sum = "string(sum($d/list/i))";

    [Test]
    [Arguments("'xsd-validation': 'strict'", "<list><i>1</i><i>3</i></list>", Sum, "4")]
    [Arguments("'xsd-validation': 'lax'", "<list><i>1</i><i>3</i></list>", Sum, "4")]
    [Arguments("'xsd-validation': 'strict'", "<list><i>x</i></list>", Sum, "FODC0014")]
    [Arguments("'xsd-validation': 'strict'", "<other/>", Sum, "FODC0014")]
    [Arguments("'xsd-validation': 'lax'", "<other/>", "string(count($d/other))", "1")]
    [Arguments("'xsd-validation': 'skip'", "<other/>", "string(count($d/other))", "1")]
    [Arguments(
        "'xsd-validation': 'strict'",
        "<list><i>1</i></list>",
        "string(data($d/list/i) instance of xs:integer)",
        "true"
    )]
    [Arguments(
        "'xsd-validation': 'strict', 'strip-space': 'all'",
        "<list> <i>4</i> </list>",
        "string(count($d/list/node()))",
        "1"
    )]
    [Arguments("'xsd-validation': 'full'", "<list/>", Sum, "FODC0008")]
    [Arguments("'xsd-validation': 'type Q{}listType'", "<list><i>1</i><i>3</i></list>", Sum, "4")]
    [Arguments("'xsd-validation': 'type Q{}listType'", "<list><i>x</i></list>", Sum, "FODC0014")]
    [Arguments("'xsd-validation': 'type Q{}nope'", "<list/>", Sum, "FODC0008")]
    [Arguments("'dtd-validation': true()", "<list/>", Sum, "FODC0007")]
    public async Task ParseXml_WithTheImportedSchema_AssessesTheParsedString(
        string options,
        string xml,
        string select,
        string expected
    ) => await Assert.That(IsValid(Import, options, xml, select, expected)).IsTrue().Because(options);

    [Test]
    public async Task ParseXml_WithoutAnImportedSchema_RaisesFODC0009() =>
        await Assert.That(IsValid("", "'xsd-validation': 'strict'", "<list/>", Sum, "FODC0009")).IsTrue();
}
