namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Ids;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>
/// When an <c>xml:id</c> attribute is an ID during schema validation. XSD 1.1 Structures, 3.17.5.3 (Validation Root Valid
/// (ID/IDREF)) and the xml:id Recommendation, appendix D.2: the attribute is an ID when a declaration of type <c>xs:ID</c> governs it.
/// A validator does not type an attribute for which no declaration exists, so an IDREF to such a value has no ID to bind to.
/// </summary>
public class XmlIdTests
{
    private const string Instance =
        "<doc xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance' xmlns:xs='http://www.w3.org/2001/XMLSchema'>"
        + "<y xml:id='abcd'/><z xsi:type='xs:IDREF'>abcd</z></doc>";

    private static async Task<bool> IsValid(string body, string instance, XsdVersion version, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var validator = await SchemaValidator
            .ForXsd()
            .WithVersion(version)
            .AddSchema($"""<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">{body}</xs:schema>""".AsMemory())
            .BuildAsync(ct);

        return validator.Validate(instance.AsSpan(), "urn:test:i.xml", ct).IsValid;
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task IdRef_ToAnXmlIdThatADeclarationTypesAsId_IsValid(XsdVersion version, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // The attribute is declared (xs:ID) on the type of y, so it is an ID and the reference binds to it.
        const string body = """
            <xs:element name="doc">
              <xs:complexType><xs:sequence>
                <xs:element name="y"><xs:complexType><xs:attribute ref="xml:id"/></xs:complexType></xs:element>
                <xs:element name="z" type="xs:IDREF"/>
              </xs:sequence></xs:complexType>
            </xs:element>
            """;
        var instance = "<doc><y xml:id='abcd'/><z>abcd</z></doc>";

        await Assert.That(await IsValid(body, instance, version, ct)).IsTrue();
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task IdRef_ToAnXmlIdNoDeclarationGoverns_IsInvalid(XsdVersion version, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // doc is xs:anyType; y has no declaration, so it is laxly assessed and no declaration governs its xml:id attribute.
        const string body = """<xs:element name="doc" type="xs:anyType"/>""";

        await Assert.That(await IsValid(body, Instance, version, ct)).IsFalse();
    }
}
