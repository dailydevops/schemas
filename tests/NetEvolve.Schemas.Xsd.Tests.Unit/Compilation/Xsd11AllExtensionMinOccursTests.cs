namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>Schemas that XSD 1.1 rejects and that the compilation accepted before (issue 2149).</summary>
public class Xsd11AllExtensionMinOccursTests
{
    private static bool IsValid(string body, XsdVersion version) =>
        Compile(
            Schema(body)
                .Replace("<xs:schema ", "<xs:schema elementFormDefault=\"qualified\" ", StringComparison.Ordinal),
            version
        ).IsValid;

    [Test]
    [Arguments(0, 1, false)]
    [Arguments(0, 0, true)]
    [Arguments(1, 1, true)]
    public async Task AllGroup_ThatExtendsAnAllGroup_KeepsTheMinOccursOfTheBase(
        int baseMin,
        int extensionMin,
        bool valid
    )
    {
        var body =
            $"<xs:complexType name=\"b\"><xs:all minOccurs=\"{baseMin}\"><xs:element name=\"c1\"/></xs:all></xs:complexType>"
            + "<xs:complexType name=\"d\"><xs:complexContent><xs:extension base=\"t:b\">"
            + $"<xs:all minOccurs=\"{extensionMin}\"><xs:element name=\"c2\"/></xs:all></xs:extension></xs:complexContent></xs:complexType>";

        await Assert.That(IsValid(body, XsdVersion.V11)).IsEqualTo(valid);
    }
}
