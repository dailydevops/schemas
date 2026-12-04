namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Assembly;

using System.Threading.Tasks;
using XsdVersion = NetEvolve.Schemas.Xml.Datatypes.Contracts.XsdVersion;

/// <summary>
/// An element that a wildcard matches has a governing type that must be the locally declared type of the same name or validly
/// derived from it (Structures 1.1, 3.4.4.2 clause 5, dynamic EDC, #2205).
/// </summary>
public class WildcardLocalDeclarationTests
{
    private const string Namespaces =
        " xmlns:t=\"urn:t\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">";

    private static string SchemaOf(string processContents, string localType = "xs:date") =>
        AssemblyFixture.WrapSchema(
            $$"""
            <xs:complexType name="zing"><xs:sequence>
              <xs:element name="e" type="{{localType}}" minOccurs="0"/>
              <xs:element name="f" type="xs:integer"/>
              <xs:any namespace="##targetNamespace" processContents="{{processContents}}" minOccurs="0" maxOccurs="unbounded"/>
            </xs:sequence></xs:complexType>
            <xs:complexType name="zang"><xs:complexContent><xs:restriction base="t:zing"><xs:sequence>
              <xs:element name="f" type="xs:integer"/>
              <xs:any namespace="##targetNamespace" processContents="{{processContents}}" minOccurs="0" maxOccurs="unbounded"/>
            </xs:sequence></xs:restriction></xs:complexContent></xs:complexType>
            <xs:element name="doc" type="t:zing"/>
            <xs:element name="zangDoc" type="t:zang"/>
            <xs:element name="e" type="xs:time"/>
            """
        );

    private static bool IsValid(string schema, string root, string body, XsdVersion version = XsdVersion.V11) =>
        AssemblyFixture.Run(AssemblyFixture.Build(schema, version), $"<t:{root}{Namespaces}{body}</t:{root}>").IsValid;

    [Test]
    [Arguments("strict")]
    [Arguments("lax")]
    public async Task Validate_WildcardElementWithAnotherTypeThanTheLocalDeclaration_IsInvalid(string process)
    {
        var valid = IsValid(SchemaOf(process), "doc", "<t:e>2008-11-03</t:e><t:f>1</t:f><t:e>12:20:02</t:e>");

        await Assert.That(valid).IsFalse();
    }

    [Test]
    public async Task Validate_SameInstanceInXsd10_IsValid()
    {
        var valid = IsValid(
            SchemaOf("lax"),
            "doc",
            "<t:e>2008-11-03</t:e><t:f>1</t:f><t:e>12:20:02</t:e>",
            XsdVersion.V10
        );

        await Assert.That(valid).IsTrue();
    }

    [Test]
    public async Task Validate_WildcardElementWithTheTypeOfTheLocalDeclaration_IsValid()
    {
        var valid = IsValid(SchemaOf("lax", "xs:time"), "doc", "<t:e>12:00:00</t:e><t:f>1</t:f><t:e>12:20:02</t:e>");

        await Assert.That(valid).IsTrue();
    }

    [Test]
    [Arguments("xs:time", false)]
    [Arguments("xs:decimal", false)]
    [Arguments("xs:int", true)]
    [Arguments("xs:integer", true)]
    public async Task Validate_WildcardElementWithXsiType_IsCheckedAgainstTheLocalDeclaration(
        string type,
        bool expected
    )
    {
        var valid = IsValid(SchemaOf("lax"), "doc", $"<t:f>1</t:f><t:f xsi:type=\"{type}\">12</t:f>");

        await Assert.That(valid).IsEqualTo(expected);
    }

    [Test]
    public async Task Validate_LocalDeclarationOfTheBaseType_IsCheckedForARestriction()
    {
        var valid = IsValid(SchemaOf("lax"), "zangDoc", "<t:f>1</t:f><t:e>12:20:02</t:e>");

        await Assert.That(valid).IsFalse();
    }

    [Test]
    public async Task Validate_ElementThatTheOpenContentWildcardMatches_IsCheckedAgainstTheLocalDeclaration()
    {
        var schema = AssemblyFixture.WrapSchema(
            """
            <xs:complexType name="zing">
              <xs:openContent mode="suffix"><xs:any namespace="##targetNamespace" processContents="lax"/></xs:openContent>
              <xs:sequence>
                <xs:element name="e" type="xs:date" minOccurs="0"/>
                <xs:element name="f" type="xs:integer"/>
              </xs:sequence>
            </xs:complexType>
            <xs:element name="doc" type="t:zing"/>
            <xs:element name="e" type="xs:time"/>
            """
        );

        var valid = IsValid(schema, "doc", "<t:f>1</t:f><t:e>12:20:02</t:e>");

        await Assert.That(valid).IsFalse();
    }

    [Test]
    public async Task Validate_WildcardElementWithoutALocalDeclaration_IsValid()
    {
        var valid = IsValid(SchemaOf("lax"), "doc", "<t:f>1</t:f><t:g xsi:type=\"xs:time\">12:20:02</t:g>");

        await Assert.That(valid).IsTrue();
    }

    [Test]
    public async Task Validate_WildcardElementThatIsNotDerivedFromALocalUnion_IsInvalid()
    {
        var schema = AssemblyFixture.WrapSchema(
            """
            <xs:complexType name="zing"><xs:sequence>
              <xs:element name="e"><xs:simpleType><xs:union memberTypes="xs:date xs:time"/></xs:simpleType></xs:element>
              <xs:any namespace="##targetNamespace" processContents="lax"/>
            </xs:sequence></xs:complexType>
            <xs:element name="doc" type="t:zing"/>
            <xs:element name="e" type="xs:duration"/>
            """
        );

        var valid = IsValid(schema, "doc", "<t:e>12:12:00</t:e><t:e>PT12H</t:e>");

        await Assert.That(valid).IsFalse();
    }
}
