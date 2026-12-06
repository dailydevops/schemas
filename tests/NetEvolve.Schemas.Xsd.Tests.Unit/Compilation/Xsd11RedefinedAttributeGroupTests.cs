namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Tests.Unit.Composition;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>Schemas that XSD 1.1 rejects and that the compilation accepted before (issue 2149).</summary>
public class Xsd11RedefinedAttributeGroupTests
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
    public async Task RedefinedAttributeGroup_ThatAllowsAProhibitedAttributeAgain_IsInvalidInXsd11()
    {
        const string original =
            "<xs:attributeGroup name=\"g\"><xs:attribute name=\"a\" use=\"prohibited\"/></xs:attributeGroup>";
        const string redefinition = "<xs:attributeGroup name=\"g\"><xs:attribute name=\"a\"/></xs:attributeGroup>";

        await Assert.That(IsValidRedefine(original, redefinition, XsdVersion.V11)).IsFalse();
    }
}
