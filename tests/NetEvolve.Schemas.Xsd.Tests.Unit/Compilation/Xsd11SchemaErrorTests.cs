namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Tests.Unit.Composition;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>Schema component constraints of XSD 1.1 that the schema must break to be rejected, and the 1.0 behavior that stays.</summary>
public class Xsd11SchemaErrorTests
{
    private const string ProhibitedFixed =
        "<xs:complexType name=\"c\"><xs:attribute name=\"a\" use=\"prohibited\" fixed=\"37\"/></xs:complexType>";

    [Test]
    public async Task ProhibitedAttributeWithFixedValue_Xsd11_IsReported()
    {
        var compilation = Compile(Schema(ProhibitedFixed), XsdVersion.V11);

        await Assert.That(Codes(compilation)).IsEquivalentTo([XsdRuleCodes.SrcAttribute]);
    }

    [Test]
    public async Task ProhibitedAttributeWithFixedValue_Xsd10_IsValid()
    {
        var compilation = Compile(Schema(ProhibitedFixed), XsdVersion.V10);

        await Assert.That(compilation.IsValid).IsTrue();
    }

    [Test]
    [Arguments("<xs:element name=\"e\" type=\"xs:NOTATION\"/>")]
    [Arguments("<xs:complexType name=\"c\"><xs:attribute name=\"a\" type=\"xs:NOTATION\"/></xs:complexType>")]
    [Arguments(
        "<xs:simpleType name=\"l\"><xs:list itemType=\"xs:NOTATION\"/></xs:simpleType><xs:attribute name=\"a\" type=\"t:l\"/>"
    )]
    [Arguments(
        "<xs:simpleType name=\"u\"><xs:union memberTypes=\"xs:QName xs:NOTATION\"/></xs:simpleType><xs:attribute name=\"a\" type=\"t:u\"/>"
    )]
    public async Task Notation_UsedDirectly_IsReported(string body)
    {
        var compilation = Compile(Schema(body), XsdVersion.V11);

        await Assert.That(Codes(compilation)).Contains(XsdRuleCodes.EnumerationRequiredNotation);
    }

    [Test]
    [Arguments("<xs:simpleType name=\"s\"><xs:restriction base=\"xs:anyAtomicType\"/></xs:simpleType>")]
    [Arguments("<xs:simpleType name=\"s\"><xs:list itemType=\"xs:anyAtomicType\"/></xs:simpleType>")]
    [Arguments("<xs:simpleType name=\"s\"><xs:union memberTypes=\"xs:anyAtomicType xs:string\"/></xs:simpleType>")]
    public async Task AnyAtomicType_AsBaseItemOrMemberType_IsReported(string body)
    {
        var compilation = Compile(Schema(body), XsdVersion.V11);

        await Assert.That(Codes(compilation)).IsEquivalentTo([XsdRuleCodes.CosStRestricts]);
    }

    [Test]
    public async Task AnyAtomicType_AsTypeOfAnElement_IsValid()
    {
        var compilation = Compile(Schema("<xs:element name=\"e\" type=\"xs:anyAtomicType\"/>"), XsdVersion.V11);

        await Assert.That(compilation.IsValid).IsTrue();
    }

    [Test]
    public async Task Mixed_OfTypeAndComplexContentThatDiffer_Xsd10_IsValid()
    {
        var compilation = Compile(
            Schema(
                "<xs:complexType name=\"b\"><xs:sequence/></xs:complexType>"
                    + "<xs:complexType name=\"d\" mixed=\"true\"><xs:complexContent mixed=\"false\"><xs:extension base=\"t:b\"/></xs:complexContent></xs:complexType>"
            ),
            XsdVersion.V10
        );

        await Assert.That(compilation.IsValid).IsTrue();
    }

    [Test]
    public async Task Mixed_OfTypeAndComplexContentThatDiffer_Xsd11_IsReported()
    {
        var version = XsdVersion.V11;
        var compilation = Compile(
            Schema(
                "<xs:complexType name=\"b\"><xs:sequence/></xs:complexType>"
                    + "<xs:complexType name=\"d\" mixed=\"true\"><xs:complexContent mixed=\"false\"><xs:extension base=\"t:b\"/></xs:complexContent></xs:complexType>"
            ),
            version
        );

        await Assert.That(Codes(compilation)).IsEquivalentTo([XsdRuleCodes.SrcCt]);
    }

    [Test]
    public async Task Mixed_OfTypeAndComplexContentThatAgree_IsValid()
    {
        var compilation = Compile(
            Schema(
                "<xs:complexType name=\"b\" mixed=\"true\"><xs:sequence/></xs:complexType>"
                    + "<xs:complexType name=\"d\" mixed=\"true\"><xs:complexContent mixed=\"1\"><xs:extension base=\"t:b\"/></xs:complexContent></xs:complexType>"
            )
        );

        await Assert.That(compilation.IsValid).IsTrue();
    }

    [Test]
    public async Task OpenContentWithModeNoneAndAWildcard_IsReported()
    {
        var compilation = Compile(
            Schema(
                "<xs:complexType name=\"c\"><xs:openContent mode=\"none\"><xs:any/></xs:openContent><xs:sequence/></xs:complexType>"
            ),
            XsdVersion.V11
        );

        await Assert.That(Codes(compilation)).IsEquivalentTo([XsdRuleCodes.SrcCt]);
    }

    [Test]
    [Arguments("true", "false")]
    [Arguments("", "true")]
    public async Task RestrictionThatChangesTheInheritableValueOfAnAttribute_IsReported(string baseValue, string value)
    {
        var inherit = string.IsNullOrEmpty(baseValue) ? string.Empty : $" inheritable=\"{baseValue}\"";
        var compilation = Compile(
            Schema(
                $"<xs:complexType name=\"b\"><xs:attribute name=\"a\"{inherit}/></xs:complexType>"
                    + $"<xs:complexType name=\"d\"><xs:complexContent><xs:restriction base=\"t:b\"><xs:attribute name=\"a\" inheritable=\"{value}\"/></xs:restriction></xs:complexContent></xs:complexType>"
            ),
            XsdVersion.V11
        );

        await Assert.That(Codes(compilation)).IsEquivalentTo([XsdRuleCodes.DerivationOkRestriction]);
    }

    [Test]
    public async Task RestrictionThatKeepsTheInheritableValueOfAnAttribute_IsValid()
    {
        var compilation = Compile(
            Schema(
                "<xs:complexType name=\"b\"><xs:attribute name=\"a\" inheritable=\"true\"/></xs:complexType>"
                    + "<xs:complexType name=\"d\"><xs:complexContent><xs:restriction base=\"t:b\"><xs:attribute name=\"a\" inheritable=\"true\"/></xs:restriction></xs:complexContent></xs:complexType>"
            ),
            XsdVersion.V11
        );

        await Assert.That(compilation.IsValid).IsTrue();
    }

    [Test]
    public async Task NotQNameWithTwoColons_IsReported()
    {
        var compilation = Compile(
            Schema(
                "<xs:complexType name=\"c\"><xs:sequence/><xs:anyAttribute notQName=\"xml:xml:lang\"/></xs:complexType>"
            ),
            XsdVersion.V11
        );

        await Assert.That(Codes(compilation)).Contains(XsdRuleCodes.SrcWildcard);
    }

    [Test]
    [Arguments(
        "<xs:element name=\"o\" type=\"xs:integer\"/><xs:element name=\"p\" substitutionGroup=\"t:o\"/>"
            + "<xs:complexType name=\"c\"><xs:all><xs:element ref=\"t:o\"/><xs:element ref=\"t:p\"/></xs:all></xs:complexType>"
    )]
    [Arguments(
        "<xs:element name=\"o\" type=\"xs:integer\"/><xs:element name=\"p\" type=\"xs:integer\"/><xs:element name=\"q\" type=\"xs:integer\" substitutionGroup=\"t:o t:p\"/>"
            + "<xs:complexType name=\"c\"><xs:all><xs:element ref=\"t:o\"/><xs:element ref=\"t:p\"/></xs:all></xs:complexType>"
    )]
    [Arguments(
        "<xs:complexType name=\"c\"><xs:all><xs:any namespace=\"urn:a urn:b\"/><xs:any namespace=\"urn:b urn:c\"/></xs:all></xs:complexType>"
    )]
    [Arguments(
        "<xs:group name=\"g\"><xs:all><xs:any namespace=\"urn:a urn:b\"/></xs:all></xs:group>"
            + "<xs:complexType name=\"c\"><xs:all><xs:group ref=\"t:g\"/><xs:any namespace=\"urn:b urn:c\"/></xs:all></xs:complexType>"
    )]
    public async Task AllGroupWithMembersThatCompete_Xsd11_IsReported(string body)
    {
        var compilation = Compile(Schema(body), XsdVersion.V11);

        await Assert.That(Codes(compilation)).Contains(XsdRuleCodes.CosNonambig);
    }

    [Test]
    [Arguments(
        "<xs:element name=\"o\" type=\"xs:integer\"/><xs:element name=\"p\" type=\"xs:integer\"/>"
            + "<xs:complexType name=\"c\"><xs:all><xs:element ref=\"t:o\"/><xs:element ref=\"t:p\"/><xs:any namespace=\"urn:b\"/></xs:all></xs:complexType>"
    )]
    [Arguments(
        "<xs:complexType name=\"c\"><xs:all><xs:any namespace=\"urn:a\"/><xs:any namespace=\"urn:b\"/><xs:element name=\"x\"/></xs:all></xs:complexType>"
    )]
    public async Task AllGroupWithMembersThatDoNotCompete_Xsd11_IsValid(string body)
    {
        var compilation = Compile(Schema(body), XsdVersion.V11);

        await Assert.That(compilation.IsValid).IsTrue();
    }

    private const string AlternativeTypes =
        "<xs:complexType name=\"z\"><xs:simpleContent><xs:extension base=\"xs:string\"><xs:attribute name=\"k\" type=\"xs:integer\"/></xs:extension></xs:simpleContent></xs:complexType>"
        + "<xs:complexType name=\"zi\"><xs:simpleContent><xs:restriction base=\"t:z\"><xs:assertion test=\"$value castable as xs:integer\"/></xs:restriction></xs:simpleContent></xs:complexType>"
        + "<xs:complexType name=\"zd\"><xs:simpleContent><xs:restriction base=\"t:z\"><xs:assertion test=\"$value castable as xs:double\"/></xs:restriction></xs:simpleContent></xs:complexType>";

    [Test]
    [Arguments("<xs:alternative type=\"t:zi\"/>", "<xs:alternative type=\"t:zd\"/>")]
    [Arguments("<xs:alternative test=\"@k='1'\" type=\"t:zi\"/>", "<xs:alternative type=\"t:zd\"/>")]
    [Arguments("<xs:alternative test=\"@k='1'\" type=\"t:zi\"/>", "")]
    [Arguments("<xs:alternative test=\"@k='1'\" type=\"t:zi\"/>", "<xs:alternative test=\"@k='1'\" type=\"t:zd\"/>")]
    [Arguments(
        "<xs:alternative test=\"@k='1'\" type=\"t:zi\"/>",
        "<xs:alternative test=\"@k='1'\" type=\"t:zi\"/><xs:alternative test=\"@k='2'\" type=\"t:zd\"/>"
    )]
    [Arguments("<xs:alternative test=\"@k='1'\" type=\"t:zi\"/>", "<xs:alternative test=\"@k='2'\" type=\"t:zi\"/>")]
    public async Task SameNamedElementsWithDifferentTypeTables_Xsd11_IsReported(string first, string second)
    {
        var compilation = Compile(
            Schema(
                AlternativeTypes
                    + $"<xs:complexType name=\"c\"><xs:sequence><xs:element name=\"a\" type=\"t:z\">{first}</xs:element><xs:element name=\"a\" type=\"t:z\">{second}</xs:element></xs:sequence></xs:complexType>"
            ),
            XsdVersion.V11
        );

        await Assert.That(Codes(compilation)).IsEquivalentTo([XsdRuleCodes.CosElementConsistent]);
    }

    [Test]
    public async Task SameNamedElementsWithEquivalentTypeTables_Xsd11_IsValid()
    {
        var table = "<xs:alternative test=\"@k='1'\" type=\"t:zi\"/><xs:alternative type=\"t:zd\"/>";
        var compilation = Compile(
            Schema(
                AlternativeTypes
                    + $"<xs:complexType name=\"c\"><xs:sequence><xs:element name=\"a\" type=\"t:z\">{table}</xs:element><xs:element name=\"a\" type=\"t:z\">{table}</xs:element></xs:sequence></xs:complexType>"
            ),
            XsdVersion.V11
        );

        await Assert.That(compilation.IsValid).IsTrue();
    }

    [Test]
    public async Task AllGroupWithACircularGroupReference_Xsd11_ReportsNoAmbiguity()
    {
        var compilation = Compile(
            Schema(
                "<xs:group name=\"g\"><xs:all><xs:group ref=\"t:g\"/><xs:any namespace=\"urn:a\"/></xs:all></xs:group>"
                    + "<xs:complexType name=\"c\"><xs:all><xs:group ref=\"t:g\"/></xs:all></xs:complexType>"
            ),
            XsdVersion.V11
        );

        await Assert.That(Codes(compilation).Contains(XsdRuleCodes.CosNonambig)).IsFalse();
    }

    [Test]
    public async Task SchemaWithTheSameIdTwice_Xsd11_IsReported()
    {
        var compilation = Compile(
            Schema("<xs:element name=\"a\" id=\"i1\"/><xs:element name=\"b\" id=\" i1 \"/>"),
            XsdVersion.V11
        );

        await Assert.That(compilation.IsValid).IsFalse();
    }

    [Test]
    public async Task OverrideThatOverridesTheSameComponentTwice_IsReported()
    {
        var resolver = new MapResolver().Add("file:///a.xsd", Schema("<xs:element name=\"e\" type=\"xs:int\"/>"));
        var root = Schema(
            "<xs:override schemaLocation=\"a.xsd\"><xs:element name=\"e\" type=\"xs:date\"/><xs:element name=\"e\" type=\"xs:time\"/></xs:override>"
        );

        var compilation = Compile(root, XsdVersion.V11, resolver);

        await Assert.That(Codes(compilation)).IsEquivalentTo([XsdRuleCodes.SrcOverride]);
    }

    [Test]
    public async Task ProhibitedAttributeWithoutFixedValue_Xsd11_IsValid()
    {
        var compilation = Compile(
            Schema("<xs:complexType name=\"c\"><xs:attribute name=\"a\" use=\"prohibited\"/></xs:complexType>"),
            XsdVersion.V11
        );

        await Assert.That(compilation.IsValid).IsTrue();
    }
}
