namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>Schemas that XSD 1.1 rejects and that the compilation accepted before (issue 2149).</summary>
public class Xsd11ComplexContentOverSimpleContentTests
{
    private static bool IsValid(string body, XsdVersion version) =>
        Compile(
            Schema(body)
                .Replace("<xs:schema ", "<xs:schema elementFormDefault=\"qualified\" ", StringComparison.Ordinal),
            version
        ).IsValid;

    [Test]
    public async Task ComplexContentExtension_OfATypeWithSimpleContent_IsInvalidInXsd11()
    {
        const string body =
            "<xs:complexType name=\"b\"><xs:simpleContent><xs:extension base=\"xs:string\"/></xs:simpleContent></xs:complexType>"
            + "<xs:complexType name=\"d\"><xs:complexContent><xs:extension base=\"t:b\"><xs:attribute name=\"x\"/></xs:extension></xs:complexContent></xs:complexType>";

        await Assert.That(IsValid(body, XsdVersion.V11)).IsFalse();
        await Assert.That(IsValid(body, XsdVersion.V10)).IsTrue();
    }
}
