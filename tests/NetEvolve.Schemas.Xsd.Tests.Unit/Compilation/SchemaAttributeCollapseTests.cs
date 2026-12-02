namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xsd.SchemaDocuments;

/// <summary>Attribute values of a schema document are stored after white space collapse and read as the schema for schemas types them (#1961).</summary>
public sealed class SchemaAttributeCollapseTests
{
    private static string Schema(string element, string attributes = "") => $"""
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="r">
            <xs:complexType>
              <xs:sequence>{element}</xs:sequence>
              {attributes}
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    [Test]
    [Arguments("maxOccurs=\"+2\"", "<r><a/><a/><a/></r>", "cvc-complex-type.2.4")]
    [Arguments("maxOccurs=\"&#x20;2&#xA;\"", "<r><a/><a/><a/></r>", "cvc-complex-type.2.4")]
    public async Task Occurrence_WithPlusOrWhiteSpace_IsReadAsTheInteger(
        string occurs,
        string instance,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator
            .ForXsd()
            .AddSchema(Schema($"<xs:element name=\"a\" {occurs}/>").AsMemory(), "urn:test:a.xsd")
            .BuildAsync(cancellationToken);

        var result = validator.Validate(instance.AsSpan(), "urn:test:i.xml", cancellationToken);

        await Assert.That(result.Issues.Select(i => i.Constraint)).Contains(code);
    }

    [Test]
    public async Task MinOccurs_WithPlus_IsReadAsTheInteger(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator
            .ForXsd()
            .AddSchema(Schema("<xs:element name=\"a\" minOccurs=\"+1\" maxOccurs=\"3\"/>").AsMemory(), "urn:test:a.xsd")
            .BuildAsync(cancellationToken);

        var result = validator.Validate("<r><a/></r>".AsSpan(), "urn:test:i.xml", cancellationToken);

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments("", "")]
    [Arguments("a b", "a b")]
    [Arguments("  ", "")]
    [Arguments(" a ", "a")]
    [Arguments("a\t\r\n b  c", "a b c")]
    public async Task Collapse_NormalizesWhiteSpace(string value, string expected)
    {
        await Assert.That(SchemaAttributeValues.Collapse(value)).IsEqualTo(expected);
    }

    [Test]
    public async Task Use_WithTrailingWhiteSpace_IsRequired(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator
            .ForXsd()
            .AddSchema(
                Schema("<xs:element name=\"a\"/>", "<xs:attribute name=\"x\" use=\"required \"/>").AsMemory(),
                "urn:test:a.xsd"
            )
            .BuildAsync(cancellationToken);

        var result = validator.Validate("<r><a/></r>".AsSpan(), "urn:test:i.xml", cancellationToken);

        await Assert.That(result.Issues.Select(i => i.Constraint)).Contains("cvc-complex-type.4");
    }
}
