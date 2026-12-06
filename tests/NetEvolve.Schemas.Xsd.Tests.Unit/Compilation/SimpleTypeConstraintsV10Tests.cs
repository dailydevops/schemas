namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>Simple type constraints that Structures 1.0 states and Structures 1.1 relaxes.</summary>
public class SimpleTypeConstraintsV10Tests
{
    [Test]
    [Arguments(XsdVersion.V10, 1)]
    [Arguments(XsdVersion.V11, 1)]
    public async Task Restriction_OfAnySimpleType_IsRejected(XsdVersion version, int expected)
    {
        var compilation = Compile(
            Schema("<xs:simpleType name=\"s\"><xs:restriction base=\"xs:anySimpleType\"/></xs:simpleType>"),
            version
        );

        await Assert.That(Codes(compilation).FindAll(c => c == XsdRuleCodes.CosStRestricts).Count).IsEqualTo(expected);
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Restriction_OfAnAtomicType_IsValid(XsdVersion version)
    {
        var compilation = Compile(
            Schema("<xs:simpleType name=\"s\"><xs:restriction base=\"xs:string\"/></xs:simpleType>"),
            version
        );

        await Assert.That(Describe(compilation)).IsEmpty();
    }

    [Test]
    [Arguments(XsdVersion.V10, 1)]
    [Arguments(XsdVersion.V11, 1)]
    public async Task Union_WithAnEmptyMemberTypesListAndNoSimpleTypeChild_IsRejected(XsdVersion version, int expected)
    {
        var compilation = Compile(
            Schema("<xs:simpleType name=\"u\"><xs:union memberTypes=\"\"/></xs:simpleType>"),
            version
        );

        await Assert
            .That(Codes(compilation).FindAll(c => c == XsdRuleCodes.SrcUnionMemberTypesOrSimpleTypes).Count)
            .IsEqualTo(expected);
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Union_WithMemberTypes_IsValid(XsdVersion version)
    {
        var compilation = Compile(
            Schema("<xs:simpleType name=\"u\"><xs:union memberTypes=\"xs:int xs:string\"/></xs:simpleType>"),
            version
        );

        await Assert.That(Describe(compilation)).IsEmpty();
    }

    [Test]
    [Arguments(XsdVersion.V10, 1)]
    [Arguments(XsdVersion.V11, 0)]
    public async Task SimpleType_FinalExtension_IsRejectedOnlyInXsd10(XsdVersion version, int expected)
    {
        var compilation = Compile(
            Schema(
                "<xs:simpleType name=\"s\" final=\"extension\"><xs:restriction base=\"xs:string\"/></xs:simpleType>"
            ),
            version
        );

        await Assert.That(Codes(compilation).FindAll(c => c == XsdRuleCodes.SrcSimpleType).Count).IsEqualTo(expected);
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task SimpleType_FinalRestriction_IsValid(XsdVersion version)
    {
        var compilation = Compile(
            Schema(
                "<xs:simpleType name=\"s\" final=\"restriction\"><xs:restriction base=\"xs:string\"/></xs:simpleType>"
            ),
            version
        );

        await Assert.That(Describe(compilation)).IsEmpty();
    }

    [Test]
    [Arguments("xs:anySimpleType", XsdVersion.V10, 0)]
    [Arguments("xs:anySimpleType", XsdVersion.V11, 1)]
    [Arguments("xs:anyAtomicType", XsdVersion.V11, 1)]
    [Arguments("xs:int", XsdVersion.V11, 0)]
    public async Task Union_WithASpecialMember_IsRejectedOnlyInXsd11(string member, XsdVersion version, int expected)
    {
        var compilation = Compile(
            Schema($"<xs:simpleType name=\"u\"><xs:union memberTypes=\"xs:string {member}\"/></xs:simpleType>"),
            version
        );

        await Assert.That(Codes(compilation).FindAll(c => c == XsdRuleCodes.CosStRestricts).Count).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<xs:extension base=\"xs:anySimpleType\"/>", "<xs:restriction base=\"t:c\"/>", XsdVersion.V10, 0)]
    [Arguments("<xs:extension base=\"xs:anySimpleType\"/>", "<xs:restriction base=\"t:c\"/>", XsdVersion.V11, 1)]
    [Arguments("<xs:extension base=\"xs:anySimpleType\"/>", "<xs:extension base=\"t:c\"/>", XsdVersion.V11, 0)]
    [Arguments("<xs:extension base=\"xs:string\"/>", "<xs:restriction base=\"t:c\"/>", XsdVersion.V11, 0)]
    public async Task SimpleContentRestriction_OfAnySimpleTypeContent_IsRejectedOnlyInXsd11(
        string baseContent,
        string derivedContent,
        XsdVersion version,
        int expected
    )
    {
        var compilation = Compile(
            Schema(
                $"<xs:complexType name=\"c\"><xs:simpleContent>{baseContent}</xs:simpleContent></xs:complexType>"
                    + $"<xs:complexType name=\"d\"><xs:simpleContent>{derivedContent}</xs:simpleContent></xs:complexType>"
            ),
            version
        );

        await Assert
            .That(Codes(compilation).FindAll(c => c == XsdRuleCodes.CosStRestricts).Count)
            .IsEqualTo(expected)
            .Because(Describe(compilation));
    }

    [Test]
    [Arguments("prohibited", "fixed=\"1\"", XsdVersion.V10, 0)]
    [Arguments("prohibited", "fixed=\"1\"", XsdVersion.V11, 1)]
    [Arguments("optional", "fixed=\"1\"", XsdVersion.V11, 0)]
    public async Task ProhibitedAttributeUse_WithFixed_IsRejectedOnlyInXsd11(
        string use,
        string constraint,
        XsdVersion version,
        int expected
    )
    {
        var compilation = Compile(
            Schema(
                $"<xs:complexType name=\"c\"><xs:attribute name=\"a\" use=\"{use}\" {constraint}/></xs:complexType>"
            ),
            version
        );

        await Assert.That(Codes(compilation).FindAll(c => c == XsdRuleCodes.SrcAttribute).Count).IsEqualTo(expected);
    }
}
