namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>Schemas that XSD 1.1 rejects and that the compilation accepted before (issue 2149).</summary>
public class Xsd11SimpleTypeFinalExtensionTests
{
    private static bool IsValid(string body, XsdVersion version) =>
        Compile(
            Schema(body)
                .Replace("<xs:schema ", "<xs:schema elementFormDefault=\"qualified\" ", StringComparison.Ordinal),
            version
        ).IsValid;

    [Test]
    [Arguments(XsdVersion.V11, "extension")]
    [Arguments(XsdVersion.V11, "#all")]
    public async Task ComplexType_ThatExtendsASimpleTypeFinalForExtension_IsInvalid(XsdVersion version, string final)
    {
        ArgumentNullException.ThrowIfNull(final);

        var body =
            $"<xs:simpleType name=\"s\" final=\"{final}\"><xs:restriction base=\"xs:string\"/></xs:simpleType>"
            + "<xs:complexType name=\"c\"><xs:simpleContent><xs:extension base=\"t:s\"><xs:attribute name=\"x\"/></xs:extension></xs:simpleContent></xs:complexType>";

        await Assert.That(IsValid(body, version)).IsFalse();
    }

    [Test]
    public async Task ComplexType_ThatExtendsASimpleTypeUnderFinalDefaultExtension_IsInvalid()
    {
        var schema = Schema(
                "<xs:simpleType name=\"s\"><xs:restriction base=\"xs:string\"/></xs:simpleType>"
                    + "<xs:complexType name=\"c\"><xs:simpleContent><xs:extension base=\"t:s\"/></xs:simpleContent></xs:complexType>"
            )
            .Replace("<xs:schema ", "<xs:schema finalDefault=\"extension\" ", StringComparison.Ordinal);

        await Assert.That(Compile(schema, XsdVersion.V11).IsValid).IsFalse();
    }
}
