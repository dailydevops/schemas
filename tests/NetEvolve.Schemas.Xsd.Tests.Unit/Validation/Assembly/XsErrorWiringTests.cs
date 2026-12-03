namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Assembly;

using System.Linq;
using System.Threading.Tasks;
using XsdVersion = NetEvolve.Schemas.Xml.Datatypes.Contracts.XsdVersion;

/// <summary>The datatype <c>xs:error</c> has an empty value space: the builder resolves it and no instance value is valid (#1431).</summary>
public class XsErrorWiringTests
{
    private const string XsiDeclarations =
        "xmlns=\"urn:t\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"";

    private static readonly string Schema = AssemblyFixture.WrapSchema(
        """
        <xs:element name="e" type="xs:error"/>
        <xs:element name="s" type="xs:anySimpleType"/>
        <xs:element name="str" type="xs:string"/>
        <xs:element name="withAttribute">
          <xs:complexType><xs:attribute name="a" type="xs:error"/></xs:complexType>
        </xs:element>
        <xs:element name="listOfError">
          <xs:simpleType><xs:list itemType="xs:error"/></xs:simpleType>
        </xs:element>
        <xs:element name="unionWithError">
          <xs:simpleType><xs:union memberTypes="xs:error xs:int"/></xs:simpleType>
        </xs:element>
        <xs:complexType name="keyed">
          <xs:simpleContent><xs:extension base="xs:string"><xs:attribute name="k" type="xs:string"/></xs:extension></xs:simpleContent>
        </xs:complexType>
        <xs:element name="alt" type="t:keyed">
          <xs:alternative test="@k = 'bad'" type="xs:error"/>
        </xs:element>
        <xs:element name="defaultError" type="t:keyed">
          <xs:alternative type="xs:error"/>
        </xs:element>
        """
    );

    [Test]
    public async Task Build_Version11_AnElementOfTypeXsError_IsNotAGateError() =>
        await Assert.That(AssemblyFixture.Build(Schema, XsdVersion.V11)).IsNotNull();

    [Test]
    [Arguments("<e xmlns=\"urn:t\"/>")]
    [Arguments("<e xmlns=\"urn:t\">x</e>")]
    [Arguments("<e xmlns=\"urn:t\">1</e>")]
    public async Task Validate_AnElementOfTypeXsError_IsNeverValid(string instance)
    {
        var result = AssemblyFixture.Run(AssemblyFixture.Build(Schema), instance);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Any(i => i.Severity == IssueSeverity.Error)).IsTrue();
    }

    [Test]
    public async Task Validate_AnAttributeOfTypeXsError_IsInvalidWhenPresentAndValidWhenAbsent()
    {
        var validator = AssemblyFixture.Build(Schema);

        await Assert.That(AssemblyFixture.Run(validator, "<withAttribute xmlns=\"urn:t\"/>").IsValid).IsTrue();
        await Assert.That(AssemblyFixture.Run(validator, "<withAttribute xmlns=\"urn:t\" a=\"\"/>").IsValid).IsFalse();
        await Assert.That(AssemblyFixture.Run(validator, "<withAttribute xmlns=\"urn:t\" a=\"1\"/>").IsValid).IsFalse();
    }

    [Test]
    public async Task Validate_AListOfXsError_IsValidOnlyWithoutItems()
    {
        var validator = AssemblyFixture.Build(Schema);

        await Assert.That(AssemblyFixture.Run(validator, "<listOfError xmlns=\"urn:t\"/>").IsValid).IsTrue();
        await Assert
            .That(AssemblyFixture.Run(validator, "<listOfError xmlns=\"urn:t\">1</listOfError>").IsValid)
            .IsFalse();
    }

    [Test]
    public async Task Validate_AUnionWithXsErrorAsAMember_SkipsTheMember()
    {
        var validator = AssemblyFixture.Build(Schema);

        await Assert
            .That(AssemblyFixture.Run(validator, "<unionWithError xmlns=\"urn:t\">5</unionWithError>").IsValid)
            .IsTrue();
        await Assert
            .That(AssemblyFixture.Run(validator, "<unionWithError xmlns=\"urn:t\">x</unionWithError>").IsValid)
            .IsFalse();
    }

    [Test]
    public async Task Validate_XsiTypeNamingXsError_IsInvalid()
    {
        var validator = AssemblyFixture.Build(Schema);

        var viaSimple = AssemblyFixture.Run(validator, $"<s {XsiDeclarations} xsi:type=\"xs:error\">1</s>");
        var viaString = AssemblyFixture.Run(validator, $"<str {XsiDeclarations} xsi:type=\"xs:error\">1</str>");

        await Assert.That(viaSimple.IsValid).IsFalse();
        await Assert.That(viaString.IsValid).IsFalse();
    }

    [Test]
    public async Task Validate_AnAlternativeOfTypeXsError_MakesTheElementInvalidOnlyWhenSelected()
    {
        var validator = AssemblyFixture.Build(Schema);

        await Assert.That(AssemblyFixture.Run(validator, "<alt xmlns=\"urn:t\" k=\"ok\">x</alt>").IsValid).IsTrue();
        await Assert.That(AssemblyFixture.Run(validator, "<alt xmlns=\"urn:t\" k=\"bad\">x</alt>").IsValid).IsFalse();
    }

    [Test]
    public async Task Validate_XsErrorAsTheDefaultAlternative_MakesEveryInstanceInvalid()
    {
        var result = AssemblyFixture.Run(
            AssemblyFixture.Build(Schema),
            "<defaultError xmlns=\"urn:t\">x</defaultError>"
        );

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task Build_Version10_XsError_StaysAnUnresolvedReference()
    {
        var schema = AssemblyFixture.WrapSchema("<xs:element name=\"e\" type=\"xs:error\"/>");

        var exception = AssemblyFixture.Failure(() => AssemblyFixture.Build(schema, XsdVersion.V10));

        await Assert.That(exception.Issues.Any(i => i.Code == XsdRuleCodes.SrcResolve)).IsTrue();
    }

    [Test]
    public async Task Build_Version11_ASchemaTypeNamedErrorOfAnotherNamespace_IsNotXsError()
    {
        var schema = AssemblyFixture.WrapSchema(
            "<xs:simpleType name=\"error\"><xs:restriction base=\"xs:string\"/></xs:simpleType><xs:element name=\"e\" type=\"t:error\"/>"
        );

        var result = AssemblyFixture.Run(AssemblyFixture.Build(schema), "<e xmlns=\"urn:t\">x</e>");

        await Assert.That(result.IsValid).IsTrue();
    }
}
