namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>Structures 1.1, 3.4.6 (cos-content-act-restrict, clause 4.6): an element of a restriction has a type table equivalent to the one of the base.</summary>
public class Xsd11TypeTableRestrictionTests
{
    private const string AlternativeTypes =
        "<xs:complexType name=\"z\"><xs:simpleContent><xs:extension base=\"xs:string\"><xs:attribute name=\"k\" type=\"xs:integer\"/></xs:extension></xs:simpleContent></xs:complexType>"
        + "<xs:complexType name=\"zi\"><xs:simpleContent><xs:restriction base=\"t:z\"><xs:assertion test=\"$value castable as xs:integer\"/></xs:restriction></xs:simpleContent></xs:complexType>"
        + "<xs:complexType name=\"zd\"><xs:simpleContent><xs:restriction base=\"t:z\"><xs:assertion test=\"$value castable as xs:double\"/></xs:restriction></xs:simpleContent></xs:complexType>";

    private static string Restriction(string baseTable, string derivedTable) =>
        AlternativeTypes
        + $"<xs:complexType name=\"B\"><xs:sequence><xs:element name=\"a\" type=\"t:z\">{baseTable}</xs:element></xs:sequence></xs:complexType>"
        + $"<xs:complexType name=\"R\"><xs:complexContent><xs:restriction base=\"t:B\"><xs:sequence><xs:element name=\"a\" type=\"t:z\">{derivedTable}</xs:element></xs:sequence></xs:restriction></xs:complexContent></xs:complexType>";

    [Test]
    [Arguments("<xs:alternative test=\"@k='1'\" type=\"t:zi\"/>", "<xs:alternative test=\"@k='1'\" type=\"t:zd\"/>")]
    [Arguments("<xs:alternative test=\"@k='1'\" type=\"t:zi\"/>", "<xs:alternative test=\"@k='2'\" type=\"t:zi\"/>")]
    [Arguments("<xs:alternative test=\"@k='1'\" type=\"t:zi\"/>", "")]
    [Arguments("", "<xs:alternative test=\"@k='1'\" type=\"t:zi\"/>")]
    [Arguments(
        "<xs:alternative test=\"@k='1'\" type=\"t:zi\"/>",
        "<xs:alternative test=\"@k='1'\" type=\"t:zi\"/><xs:alternative type=\"t:zd\"/>"
    )]
    public async Task Restriction_WithADifferentTypeTable_IsReported(string baseTable, string derivedTable)
    {
        var compilation = Compile(Schema(Restriction(baseTable, derivedTable)), XsdVersion.V11);

        await Assert.That(Codes(compilation)).IsEquivalentTo([XsdRuleCodes.CosContentActRestrict]);
    }

    [Test]
    [Arguments("", "")]
    [Arguments("<xs:alternative test=\"@k='1'\" type=\"t:zi\"/>", "<xs:alternative test=\"@k='1'\" type=\"t:zi\"/>")]
    public async Task Restriction_WithAnEquivalentTypeTable_IsValid(string baseTable, string derivedTable)
    {
        var compilation = Compile(Schema(Restriction(baseTable, derivedTable)), XsdVersion.V11);

        await Assert.That(compilation.IsValid).IsTrue();
    }
}
