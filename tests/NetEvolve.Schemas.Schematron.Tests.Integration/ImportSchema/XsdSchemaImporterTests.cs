namespace NetEvolve.Schemas.Schematron.Tests.Integration.ImportSchema;

using System.Text;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Testing.Fakes;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// <c>xsl:import-schema</c> with a <c>schema-location</c> (DEF-11, #23, slice 1): the Xsd importer makes the simple types of the imported
/// schema usable in <c>cast as</c>, <c>castable as</c>, <c>instance of</c>, and the <see langword="as"/> of a stylesheet function.
/// </summary>
public class XsdSchemaImporterTests
{
    private const string Types = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:types" xmlns:t="urn:types">
          <xs:simpleType name="Code">
            <xs:restriction base="xs:string"><xs:pattern value="[A-Z]{3}"/></xs:restriction>
          </xs:simpleType>
        </xs:schema>
        """;

    private static string Schema(string declarations, string test) => $$"""
        <schema xmlns="http://purl.oclc.org/dsdl/schematron" queryBinding="xslt3" schematronEdition="2025"
                xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:t="urn:types" xmlns:f="urn:f">
          <ns prefix="t" uri="urn:types"/>
          <ns prefix="f" uri="urn:f"/>
          {{declarations}}
          <pattern id="p"><rule context="a"><assert test="{{test}}">Failed.</assert></rule></pattern>
        </schema>
        """;

    private const string Import = "<xsl:import-schema namespace=\"urn:types\" schema-location=\"types.xsd\"/>";

    private static SchematronValidatorBuilder Builder(string schema, bool withImporter = true)
    {
        var files = new InMemoryResourceResolver().Add("file:///types.xsd", Encoding.UTF8.GetBytes(Types));
        var builder = SchemaValidator.ForSchematron(schema.AsSpan(), "file:///rules.sch").WithResolver(files);
        return withImporter ? builder.WithSchemaImporter(new XsdSchemaImporter()) : builder;
    }

    private static bool IsValid(string schema, string instance) =>
        Builder(schema).Build().Validate(instance.AsSpan(), "file:///doc.xml").IsValid;

    [Test]
    [Arguments("@c castable as t:Code", "<a c=\"ABC\"/>", true)]
    [Arguments("@c castable as t:Code", "<a c=\"abc\"/>", false)]
    [Arguments("(@c cast as t:Code) instance of t:Code", "<a c=\"ABC\"/>", true)]
    [Arguments("('ABC' cast as t:Code) instance of xs:integer", "<a/>", false)]
    public async Task ImportedSimpleType_IsUsableInCastAndInstanceOf(string test, string instance, bool valid) =>
        await Assert.That(IsValid(Schema(Import, test), instance)).IsEqualTo(valid);

    [Test]
    [Arguments("f:ok(@c cast as t:Code)", true)]
    [Arguments("f:ok(1)", false)]
    public async Task ImportedSimpleType_IsUsableInTheAsOfAFunctionParameter(string call, bool valid)
    {
        const string function =
            "<xsl:function name=\"f:ok\" as=\"xs:boolean\"><xsl:param name=\"c\" as=\"t:Code\"/>"
            + "<xsl:sequence select=\"true()\"/></xsl:function>";

        await Assert.That(IsValid(Schema(Import + function, call), "<a c=\"ABC\"/>")).IsEqualTo(valid);
    }

    [Test]
    public async Task WithoutAnImporter_ImportSchemaStaysUnsupported()
    {
        var failure = Capture(() => _ = Builder(Schema(Import, "true()"), withImporter: false).Build());

        await Assert.That(failure.Issues.Single().Message).Contains("xsl:import-schema");
    }

    [Test]
    public async Task UnresolvableSchemaLocation_FailsTheBuild()
    {
        var schema = Schema("<xsl:import-schema namespace=\"urn:types\" schema-location=\"missing.xsd\"/>", "true()");

        var failure = Capture(() => _ = Builder(schema).Build());

        await Assert.That(failure.Issues).IsNotEmpty();
    }

    private static SchemaCompilationException Capture(Action action)
    {
        try
        {
            action();
        }
        catch (SchemaCompilationException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("The action did not throw a SchemaCompilationException.");
    }
}
