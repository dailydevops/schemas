namespace NetEvolve.Schemas.Schematron.Tests.Integration.ImportSchema;

using System.Text;
using NetEvolve.Schemas.Testing.Fakes;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// <c>type</c> on <c>xsl:source-document</c> (#3230) and the <c>type Q{uri}local</c> mode of the <c>xsd-validation</c> option of
/// <c>doc()</c> and <c>document()</c>: the document element is validated against a named type of the imported schema.
/// </summary>
public class SourceDocumentTypeTests
{
    private const string Types = """
        <xs:complexType name="listType"><xs:sequence><xs:element name="i" type="xs:integer" maxOccurs="unbounded"/></xs:sequence></xs:complexType>
        <xs:complexType name="baseType"><xs:sequence><xs:element name="i" type="xs:integer"/></xs:sequence></xs:complexType>
        <xs:complexType name="derivedType"><xs:complexContent><xs:extension base="baseType"><xs:sequence><xs:element name="j" type="xs:integer"/></xs:sequence></xs:extension></xs:complexContent></xs:complexType>
        <xs:simpleType name="positive"><xs:restriction base="xs:integer"><xs:minInclusive value="1"/></xs:restriction></xs:simpleType>
        """;

    // The types without a namespace and the types of urn:t; neither schema declares a global element, so only a type can assess a root.
    private const string Plain = $"""<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">{Types}</xs:schema>""";

    private const string Named = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:t="urn:t" targetNamespace="urn:t" elementFormDefault="qualified">
        <xs:complexType name="listType"><xs:sequence><xs:element name="i" type="xs:integer" maxOccurs="unbounded"/></xs:sequence></xs:complexType>
        </xs:schema>
        """;

    // No global element: the constraints below are reachable through the named type only.
    private const string Constrained = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:complexType name="refs">
            <xs:sequence>
              <xs:element name="a" maxOccurs="unbounded"><xs:complexType><xs:attribute name="id" type="xs:ID"/><xs:attribute name="to" type="xs:IDREF"/></xs:complexType></xs:element>
            </xs:sequence>
          </xs:complexType>
          <xs:complexType name="keyed">
            <xs:sequence>
              <xs:element name="r">
                <xs:complexType><xs:sequence><xs:element name="item" maxOccurs="unbounded"><xs:complexType><xs:attribute name="k" type="xs:string"/></xs:complexType></xs:element></xs:sequence></xs:complexType>
                <xs:unique name="u"><xs:selector xpath="item"/><xs:field xpath="@k"/></xs:unique>
              </xs:element>
            </xs:sequence>
          </xs:complexType>
        </xs:schema>
        """;

    private const string Import = "<xsl:import-schema schema-location=\"types.xsd\"/>";

    private static SchematronValidatorBuilder Builder(
        string attributes,
        string declarations = Import,
        string binding = "xslt4",
        string test = "f:load() = '4'",
        string select = "string(sum(*/i))",
        string body = "",
        string? content = null
    )
    {
        var schema = $$"""
            <schema xmlns="http://purl.oclc.org/dsdl/schematron" queryBinding="{{binding}}" schematronEdition="2025"
                    xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:f="urn:f" xmlns:t="urn:t" xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:err="http://www.w3.org/2005/xqt-errors">
              <ns prefix="f" uri="urn:f"/>
              <ns prefix="xs" uri="http://www.w3.org/2001/XMLSchema"/>
              <ns prefix="err" uri="http://www.w3.org/2005/xqt-errors"/>
              {{declarations}}
              <xsl:function name="f:load">
                <xsl:try>
                  <xsl:source-document href="doc.xml" {{attributes}}>{{content
                ?? $"<xsl:sequence select=\"{select}\"/>"}}</xsl:source-document>
                  <xsl:catch errors="*" select="local-name-from-QName($err:code)"/>
                </xsl:try>
              </xsl:function>
              {{body}}
              <pattern id="p"><rule context="a"><assert test="{{test}}">Failed.</assert></rule></pattern>
            </schema>
            """;
        return SchemaValidator
            .ForSchematron(schema.AsSpan(), "file:///rules.sch")
            .WithSchemaImporter(new XsdSchemaImporter());
    }

    private static bool IsValid(SchematronValidatorBuilder builder, string document, string types = Plain)
    {
        var files = new InMemoryResourceResolver()
            .Add("file:///types.xsd", Encoding.UTF8.GetBytes(types))
            .Add("file:///doc.xml", Encoding.UTF8.GetBytes(document));
        return builder.WithResolver(files).Build().Validate("<a/>".AsSpan(), "file:///doc.xml").IsValid;
    }

    [Test]
    [Arguments("type=\"listType\"", "<root><i>1</i><i>3</i></root>", "f:load() = '4'")]
    [Arguments("type=\"Q{}listType\"", "<root><i>1</i><i>3</i></root>", "f:load() = '4'")]
    [Arguments("type=\"listType\"", "<root><i>x</i></root>", "f:load() = 'XTTE1540'")]
    [Arguments("type=\"listType\"", "<root><k/></root>", "f:load() = 'XTTE1540'")]
    [Arguments("type=\"listType\"", "<root><i>1</i></root><!-- c -->", "f:load() = '1'")]
    public async Task Type_AssessesTheDocumentElementAgainstTheNamedType(
        string attributes,
        string document,
        string test
    ) => await Assert.That(IsValid(Builder(attributes, test: test), document)).IsTrue().Because(test);

    [Test]
    public async Task Type_OfAStreamableSourceDocument_IsNotSkipped()
    {
        const string attributes = "streamable=\"yes\" type=\"listType\"";
        const string content = "<xsl:for-each select=\"root/i\"><xsl:sequence select=\"string(.)\"/></xsl:for-each>";
        var builder = Builder(attributes, test: "f:load() = 'XTTE1540'", content: content);

        await Assert.That(IsValid(builder, "<root><i>x</i></root>")).IsTrue();
    }

    [Test]
    [Arguments("type=\"positive\"", "<n>5</n>", "f:load() = 'true'")]
    [Arguments("type=\"positive\"", "<n>0</n>", "f:load() = 'XTTE1540'")]
    [Arguments("type=\"xs:integer\"", "<n>5</n>", "f:load() = 'true'")]
    [Arguments("type=\"xs:integer\"", "<n>x</n>", "f:load() = 'XTTE1540'")]
    [Arguments("type=\"xs:IDREF\"", "<n>missing</n>", "f:load() = 'XTTE1540'")]
    public async Task Type_AssessesTheDocumentElementAgainstASimpleType(
        string attributes,
        string document,
        string test
    ) =>
        await Assert
            .That(IsValid(Builder(attributes, test: test, select: "string(data(*) instance of xs:integer)"), document))
            .IsTrue()
            .Because(test);

    [Test]
    [Arguments("refs", "<root><a id=\"x\"/><a id=\"y\" to=\"x\"/></root>", "f:load() = '2'")]
    [Arguments("refs", "<root><a id=\"x\"/><a id=\"x\"/></root>", "f:load() = 'XTTE1540'")]
    [Arguments("refs", "<root><a id=\"x\" to=\"missing\"/></root>", "f:load() = 'XTTE1540'")]
    [Arguments("keyed", "<root><r><item k=\"1\"/><item k=\"2\"/></r></root>", "f:load() = '2'")]
    [Arguments("keyed", "<root><r><item k=\"1\"/><item k=\"1\"/></r></root>", "f:load() = 'XTTE1540'")]
    public async Task Type_ChecksTheConstraintsThatOnlyTheTypeReaches(string type, string document, string test) =>
        await Assert
            .That(
                IsValid(
                    Builder($"type=\"{type}\"", test: test, select: "string(count(descendant::*[not(*)]))"),
                    document,
                    Constrained
                )
            )
            .IsTrue()
            .Because(test);

    [Test]
    public async Task Type_TypesTheNodes() =>
        await Assert
            .That(
                IsValid(
                    Builder(
                        "type=\"listType\"",
                        test: "f:load() = 'true'",
                        select: "string(data(*/i[1]) instance of xs:integer)"
                    ),
                    "<root><i>1</i></root>"
                )
            )
            .IsTrue();

    [Test]
    [Arguments("type=\"t:listType\"", "f:load() = '4'")]
    [Arguments("type=\"Q{urn:t}listType\"", "f:load() = '4'")]
    [Arguments("type=\"listType\" xpath-default-namespace=\"urn:t\"", "f:load() = '4'")]
    public async Task Type_ResolvesTheNameInTheNamespaceOfTheSchema(string attributes, string test) =>
        await Assert
            .That(
                IsValid(
                    Builder(attributes, test: test, select: "string(sum(*/*))"),
                    "<root xmlns=\"urn:t\"><i>1</i><i>3</i></root>",
                    Named
                )
            )
            .IsTrue()
            .Because(attributes);

    [Test]
    [Arguments(
        "<root xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:type=\"derivedType\"><i>1</i><j>2</j></root>",
        "f:load() = '3'"
    )]
    [Arguments("<root><i>1</i><j>2</j></root>", "f:load() = 'XTTE1540'")]
    public async Task Type_FollowsAnXsiTypeThatIsDerivedFromTheNamedType(string document, string test) =>
        await Assert
            .That(IsValid(Builder("type=\"baseType\"", test: test, select: "string(sum(*/*))"), document))
            .IsTrue()
            .Because(test);

    [Test]
    public async Task Type_Untyped_StripsTheAnnotations() =>
        await Assert
            .That(
                IsValid(
                    Builder("type=\"xs:untyped\"", test: "f:load() = '1'", select: "string(count(*))"),
                    "<root><anything/></root>"
                )
            )
            .IsTrue();

    [Test]
    public async Task Type_DoesNotShareADocumentWithAnotherValidationOfTheSameUri() =>
        await Assert
            .That(
                IsValid(
                    Builder(
                        "validation=\"strict\"",
                        test: "f:load() = 'XTTE1510' and f:typed() = '4' and f:other() = 'XTTE1540'",
                        body: """
                        <xsl:function name="f:typed"><xsl:try>
                          <xsl:source-document href="doc.xml" type="listType"><xsl:sequence select="string(sum(*/i))"/></xsl:source-document>
                          <xsl:catch errors="*" select="local-name-from-QName($err:code)"/></xsl:try></xsl:function>
                        <xsl:function name="f:other"><xsl:try>
                          <xsl:source-document href="doc.xml" type="baseType"><xsl:sequence select="string(sum(*/i))"/></xsl:source-document>
                          <xsl:catch errors="*" select="local-name-from-QName($err:code)"/></xsl:try></xsl:function>
                        """
                    ),
                    "<root><i>1</i><i>3</i></root>"
                )
            )
            .IsTrue();

    [Test]
    [Arguments("type=\"nope\"", Import, "xslt4")]
    [Arguments("type=\"p:listType\"", Import, "xslt4")]
    [Arguments("type=\"not a name\"", Import, "xslt4")]
    [Arguments("type=\"xs:untypedAtomic\"", Import, "xslt4")]
    [Arguments("type=\"listType\"", "", "xslt4")]
    [Arguments("type=\"listType\"", Import + Import, "xslt4")]
    [Arguments("type=\"listType\"", Import, "xslt3")]
    public async Task Type_WithoutWhatItNeeds_FailsTheBuild(string attributes, string declarations, string binding)
    {
        var builder = Builder(attributes, declarations, binding);

        await Assert.That(() => IsValid(builder, "<root/>")).Throws<SchemaCompilationException>();
    }

    [Test]
    public async Task Type_UnprefixedWithoutADefaultNamespace_IsNotATypeOfANamespacedSchema()
    {
        var builder = Builder("type=\"listType\"", select: "string(sum(*/*))");

        var failure = await Assert
            .That(() => IsValid(builder, "<root xmlns=\"urn:t\"><i>1</i></root>", Named))
            .Throws<SchemaCompilationException>();

        await Assert.That(failure!.Issues[0].Message).Contains("XTSE1520");
    }

    [Test]
    [Arguments("nope")]
    [Arguments("p:listType")]
    [Arguments("not a name")]
    public async Task Type_WithAnUnusableName_IsXTSE1520(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var builder = Builder($"type=\"{name}\"");

        var failure = await Assert.That(() => IsValid(builder, "<root/>")).Throws<SchemaCompilationException>();

        await Assert.That(failure!.Issues[0].Message).Contains("XTSE1520");
    }

    private static SchematronValidatorBuilder DocBuilder(string call, string expected)
    {
        var schema = $$"""
            <schema xmlns="http://purl.oclc.org/dsdl/schematron" queryBinding="xslt4" schematronEdition="2025"
                    xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:f="urn:f" xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:err="http://www.w3.org/2005/xqt-errors">
              <ns prefix="f" uri="urn:f"/>
              <ns prefix="xs" uri="http://www.w3.org/2001/XMLSchema"/>
              <ns prefix="err" uri="http://www.w3.org/2005/xqt-errors"/>
              {{Import}}
              <xsl:function name="f:load">
                <xsl:try>
                  <xsl:sequence select="string(sum({{call}}/*/i))"/>
                  <xsl:catch errors="*" select="local-name-from-QName($err:code)"/>
                </xsl:try>
              </xsl:function>
              <pattern id="p"><rule context="a"><assert test="f:load() = '{{expected}}'">Failed.</assert></rule></pattern>
            </schema>
            """;
        return SchemaValidator
            .ForSchematron(schema.AsSpan(), "file:///rules.sch")
            .WithSchemaImporter(new XsdSchemaImporter());
    }

    [Test]
    [Arguments("doc('doc.xml', map{'xsd-validation': 'type Q{}listType'})", "<root><i>1</i><i>3</i></root>")]
    [Arguments("document('doc.xml', map{'xsd-validation': 'type Q{}listType'})", "<root><i>1</i><i>3</i></root>")]
    public async Task XsdValidationOption_WithAType_ValidatesTheDocumentElement(string call, string document) =>
        await Assert.That(IsValid(DocBuilder(call, "4"), document)).IsTrue();

    [Test]
    [Arguments("doc('doc.xml', map{'xsd-validation': 'type Q{}listType'})", "<root><i>x</i></root>", "FODC0014")]
    [Arguments("doc('doc.xml', map{'xsd-validation': 'type Q{}nope'})", "<root><i>1</i></root>", "FODC0008")]
    [Arguments("doc('doc.xml', map{'xsd-validation': 'type listType'})", "<root><i>1</i></root>", "FODC0008")]
    [Arguments(
        "doc('doc.xml', map{'xsd-validation': 'type Q{http://www.w3.org/2001/XMLSchema}untyped'})",
        "<root><i>1</i></root>",
        "FODC0008"
    )]
    public async Task XsdValidationOption_WithAnUnusableType_RaisesTheError(
        string call,
        string document,
        string code
    ) => await Assert.That(IsValid(DocBuilder(call, code), document)).IsTrue().Because(code);
}
