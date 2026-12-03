namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Assembly;

using System.Threading.Tasks;

/// <summary>
/// An <c>xsi:type</c> names a type that is validly derived from the declared type; a member of the union that a restricted member
/// is derived from is not a member of the declared union (Structures 1.1, Type Derivation OK (Simple), #2154).
/// </summary>
public class XsiTypeUnionMemberTests
{
    private const string Open =
        "<r xmlns=\"urn:t\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">";

    // chap is a union of dt and time; dt restricts the union of date and dateTime by a pattern.
    private static readonly string Schema = AssemblyFixture.WrapSchema(
        """
        <xs:element name="r"><xs:complexType><xs:sequence><xs:element name="chap" type="t:chap" maxOccurs="unbounded"/></xs:sequence></xs:complexType></xs:element>
        <xs:simpleType name="chap"><xs:union memberTypes="t:dt xs:time"/></xs:simpleType>
        <xs:simpleType name="dt">
          <xs:restriction><xs:simpleType><xs:union memberTypes="xs:date xs:dateTime"/></xs:simpleType><xs:pattern value=".*Z"/></xs:restriction>
        </xs:simpleType>
        <xs:simpleType name="plain"><xs:union memberTypes="xs:date xs:time"/></xs:simpleType>
        <xs:element name="q"><xs:complexType><xs:sequence><xs:element name="chap" type="t:plain" maxOccurs="unbounded"/></xs:sequence></xs:complexType></xs:element>
        """
    );

    [Test]
    [Arguments("xs:date", "2010-10-12Z", false)]
    [Arguments("xs:time", "12:20:02Z", true)]
    [Arguments("t:dt", "2010-10-12Z", true)]
    public async Task Validate_XsiTypeNamingAMemberOfARestrictedMember_IsNotValid(
        string type,
        string value,
        bool expected
    )
    {
        var instance =
            Open.Replace("<r ", "<r xmlns:t=\"urn:t\" ", System.StringComparison.Ordinal)
            + $"<chap xsi:type=\"{type}\">{value}</chap></r>";

        var result = AssemblyFixture.Run(AssemblyFixture.Build(Schema), instance);

        await Assert.That(result.IsValid).IsEqualTo(expected);
    }

    [Test]
    public async Task Validate_XsiTypeNamingAMemberOfAnUnrestrictedUnion_IsValid()
    {
        var instance =
            "<q xmlns=\"urn:t\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"><chap xsi:type=\"xs:date\">2010-10-12Z</chap></q>";

        var result = AssemblyFixture.Run(AssemblyFixture.Build(Schema), instance);

        await Assert.That(result.IsValid).IsTrue();
    }
}
