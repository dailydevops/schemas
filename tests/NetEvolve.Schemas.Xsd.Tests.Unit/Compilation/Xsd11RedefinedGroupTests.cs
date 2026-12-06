namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Tests.Unit.Composition;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>Schemas that XSD 1.1 rejects and that the compilation accepted before (issue 2149).</summary>
public class Xsd11RedefinedGroupTests
{
    private static bool IsValidRedefine(string original, string redefinition, XsdVersion version)
    {
        var resolver = new MapResolver().Add("file:///a.xsd", Schema(original));
        return Compile(
            Schema($"<xs:redefine schemaLocation=\"a.xsd\">{redefinition}</xs:redefine>"),
            version,
            resolver
        ).IsValid;
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task RedefinedGroup_ThatAcceptsMoreThanTheOriginal_IsInvalid(XsdVersion version)
    {
        const string original = "<xs:group name=\"g\"><xs:sequence><xs:element name=\"a\"/></xs:sequence></xs:group>";
        const string wider =
            "<xs:group name=\"g\"><xs:sequence><xs:element name=\"a\"/><xs:element name=\"b\"/></xs:sequence></xs:group>";

        await Assert.That(IsValidRedefine(original, wider, version)).IsFalse();
    }

    [Test]
    public async Task RedefinedGroup_ThatRestrictsTheOriginal_IsValidInXsd11()
    {
        const string original =
            "<xs:group name=\"g\"><xs:sequence><xs:element name=\"a\"/><xs:element name=\"b\" minOccurs=\"0\"/></xs:sequence></xs:group>";
        const string narrower = "<xs:group name=\"g\"><xs:sequence><xs:element name=\"a\"/></xs:sequence></xs:group>";

        await Assert.That(IsValidRedefine(original, narrower, XsdVersion.V11)).IsTrue();
    }
}
