namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>Schemas that XSD 1.1 rejects and that the compilation accepted before (issue 2149).</summary>
public class Xsd11SubstitutionGroupMembersTests
{
    private static bool IsValid(string body, XsdVersion version) =>
        Compile(
            Schema(body)
                .Replace("<xs:schema ", "<xs:schema elementFormDefault=\"qualified\" ", StringComparison.Ordinal),
            version
        ).IsValid;

    private const string AbstractMember =
        "<xs:element name=\"e\" type=\"xs:string\"/>"
        + "<xs:element name=\"e1\" substitutionGroup=\"t:e\" abstract=\"true\"/>";

    [Test]
    [Arguments(XsdVersion.V10, true)]
    [Arguments(XsdVersion.V11, false)]
    public async Task Choice_OfAHeadAndALocalElementNamedLikeAnAbstractMember_IsAmbiguousInXsd11Only(
        XsdVersion version,
        bool valid
    )
    {
        var body =
            AbstractMember
            + "<xs:complexType name=\"c\"><xs:choice><xs:element ref=\"t:e\"/><xs:element name=\"e1\" type=\"xs:string\"/></xs:choice></xs:complexType>";

        await Assert.That(IsValid(body, version)).IsEqualTo(valid);
    }

    [Test]
    [Arguments(XsdVersion.V10, true)]
    [Arguments(XsdVersion.V11, false)]
    public async Task Sequence_OfAHeadAndALocalElementOfAnAbstractMemberWithAnotherType_IsInconsistentInXsd11Only(
        XsdVersion version,
        bool valid
    )
    {
        var body =
            AbstractMember
            + "<xs:complexType name=\"c\"><xs:sequence><xs:element ref=\"t:e\"/><xs:element name=\"e1\" type=\"xs:integer\"/></xs:sequence></xs:complexType>";

        await Assert.That(IsValid(body, version)).IsEqualTo(valid);
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Sequence_OfAHeadAndALocalElementOfAConcreteMemberWithAnotherType_IsInconsistent(
        XsdVersion version
    )
    {
        const string body =
            "<xs:element name=\"e\" type=\"xs:string\"/>"
            + "<xs:element name=\"e1\" substitutionGroup=\"t:e\"/>"
            + "<xs:complexType name=\"c\"><xs:sequence><xs:element ref=\"t:e\"/><xs:element name=\"e1\" type=\"xs:date\"/></xs:sequence></xs:complexType>";

        await Assert.That(IsValid(body, version)).IsFalse();
    }
}
