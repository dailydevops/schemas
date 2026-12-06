namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Assembly;

using System.Linq;
using System.Threading.Tasks;
using XsdVersion = NetEvolve.Schemas.Xml.Datatypes.Contracts.XsdVersion;

/// <summary>The datatype <c>xs:precisionDecimal</c> and its facets <c>totalDigits</c>, <c>maxScale</c>, and <c>minScale</c> are wired into the builder and the validator (#64, #1431).</summary>
public class XsPrecisionDecimalWiringTests
{
    private static readonly string Schema = AssemblyFixture.WrapSchema(
        """
        <xs:element name="p" type="xs:precisionDecimal"/>
        <xs:simpleType name="price">
          <xs:restriction base="xs:precisionDecimal">
            <xs:totalDigits value="5"/>
            <xs:maxScale value="2"/>
            <xs:minScale value="2"/>
            <xs:maxInclusive value="99.99"/>
          </xs:restriction>
        </xs:simpleType>
        <xs:element name="price" type="t:price"/>
        <xs:simpleType name="multipleOfTen">
          <xs:restriction base="xs:precisionDecimal"><xs:maxScale value="-1"/></xs:restriction>
        </xs:simpleType>
        <xs:element name="tens" type="t:multipleOfTen"/>
        <xs:simpleType name="grade">
          <xs:restriction base="xs:precisionDecimal">
            <xs:enumeration value="1.0"/>
            <xs:enumeration value="NaN"/>
            <xs:enumeration value="-INF"/>
          </xs:restriction>
        </xs:simpleType>
        <xs:element name="grade" type="t:grade"/>
        <xs:simpleType name="positive">
          <xs:restriction base="xs:precisionDecimal"><xs:minExclusive value="0"/></xs:restriction>
        </xs:simpleType>
        <xs:element name="positive" type="t:positive"/>
        <xs:element name="list"><xs:simpleType><xs:list itemType="xs:precisionDecimal"/></xs:simpleType></xs:element>
        <xs:element name="pat">
          <xs:simpleType><xs:restriction base="xs:precisionDecimal"><xs:pattern value="[0-9]+\.[0-9]"/></xs:restriction></xs:simpleType>
        </xs:element>
        """
    );

    [Test]
    [Arguments("<p xmlns=\"urn:t\">1.50</p>", true)]
    [Arguments("<p xmlns=\"urn:t\">-0</p>", true)]
    [Arguments("<p xmlns=\"urn:t\"> 1.5e3 </p>", true)]
    [Arguments("<p xmlns=\"urn:t\">INF</p>", true)]
    [Arguments("<p xmlns=\"urn:t\">-INF</p>", true)]
    [Arguments("<p xmlns=\"urn:t\">NaN</p>", true)]
    [Arguments("<p xmlns=\"urn:t\"></p>", false)]
    [Arguments("<p xmlns=\"urn:t\">1,5</p>", false)]
    [Arguments("<p xmlns=\"urn:t\">inf</p>", false)]
    [Arguments("<p xmlns=\"urn:t\">+NaN</p>", false)]
    [Arguments("<p xmlns=\"urn:t\">0x1</p>", false)]
    public async Task Validate_LexicalSpace(string instance, bool expected) =>
        await Assert.That(AssemblyFixture.Run(AssemblyFixture.Build(Schema), instance).IsValid).IsEqualTo(expected);

    [Test]
    [Arguments("<price xmlns=\"urn:t\">12.50</price>", true)]
    [Arguments("<price xmlns=\"urn:t\">99.99</price>", true)]
    [Arguments("<price xmlns=\"urn:t\">12.5</price>", false)]
    [Arguments("<price xmlns=\"urn:t\">12.500</price>", false)]
    [Arguments("<price xmlns=\"urn:t\">123.45</price>", false)]
    [Arguments("<price xmlns=\"urn:t\">100.00</price>", false)]
    [Arguments("<price xmlns=\"urn:t\">NaN</price>", false)]
    [Arguments("<price xmlns=\"urn:t\">INF</price>", false)]
    [Arguments("<price xmlns=\"urn:t\">-INF</price>", true)]
    [Arguments("<tens xmlns=\"urn:t\">3.0e2</tens>", true)]
    [Arguments("<tens xmlns=\"urn:t\">300</tens>", false)]
    [Arguments("<tens xmlns=\"urn:t\">NaN</tens>", true)]
    public async Task Validate_TotalDigitsMaxScaleMinScaleAndBounds(string instance, bool expected) =>
        await Assert.That(AssemblyFixture.Run(AssemblyFixture.Build(Schema), instance).IsValid).IsEqualTo(expected);

    [Test]
    [Arguments("<grade xmlns=\"urn:t\">1.00</grade>", true)]
    [Arguments("<grade xmlns=\"urn:t\">NaN</grade>", true)]
    [Arguments("<grade xmlns=\"urn:t\">-INF</grade>", true)]
    [Arguments("<grade xmlns=\"urn:t\">INF</grade>", false)]
    [Arguments("<grade xmlns=\"urn:t\">2</grade>", false)]
    public async Task Validate_EnumerationComparesInTheValueSpace(string instance, bool expected) =>
        await Assert.That(AssemblyFixture.Run(AssemblyFixture.Build(Schema), instance).IsValid).IsEqualTo(expected);

    [Test]
    [Arguments("<positive xmlns=\"urn:t\">0.001</positive>", true)]
    [Arguments("<positive xmlns=\"urn:t\">INF</positive>", true)]
    [Arguments("<positive xmlns=\"urn:t\">0.0</positive>", false)]
    [Arguments("<positive xmlns=\"urn:t\">-0</positive>", false)]
    [Arguments("<positive xmlns=\"urn:t\">NaN</positive>", false)]
    public async Task Validate_BoundsUseThePartialOrder(string instance, bool expected) =>
        await Assert.That(AssemblyFixture.Run(AssemblyFixture.Build(Schema), instance).IsValid).IsEqualTo(expected);

    [Test]
    [Arguments("<list xmlns=\"urn:t\">1 2.0 NaN INF</list>", true)]
    [Arguments("<list xmlns=\"urn:t\">1 x</list>", false)]
    [Arguments("<pat xmlns=\"urn:t\">1.5</pat>", true)]
    [Arguments("<pat xmlns=\"urn:t\">1.50</pat>", false)]
    public async Task Validate_ListAndPattern(string instance, bool expected) =>
        await Assert.That(AssemblyFixture.Run(AssemblyFixture.Build(Schema), instance).IsValid).IsEqualTo(expected);

    [Test]
    [Arguments("<xs:totalDigits value=\"0\"/>")]
    [Arguments("<xs:maxScale value=\"x\"/>")]
    [Arguments("<xs:minScale value=\"1.5\"/>")]
    [Arguments("<xs:fractionDigits value=\"2\"/>")]
    [Arguments("<xs:length value=\"2\"/>")]
    [Arguments("<xs:maxScale value=\"2\"/><xs:minScale value=\"3\"/>")]
    public async Task Build_AnInvalidFacetOfPrecisionDecimal_IsASchemaError(string facets)
    {
        var schema = AssemblyFixture.WrapSchema(
            $"<xs:simpleType name=\"s\"><xs:restriction base=\"xs:precisionDecimal\">{facets}</xs:restriction></xs:simpleType>"
        );

        var exception = AssemblyFixture.Failure(() => AssemblyFixture.Build(schema));

        await Assert.That(exception.Issues.Any(i => i.Severity == IssueSeverity.Error)).IsTrue();
    }

    [Test]
    [Arguments("<xs:maxScale value=\"3\"/>")]
    [Arguments("<xs:minScale value=\"1\"/>")]
    [Arguments("<xs:totalDigits value=\"6\"/>")]
    public async Task Build_ALooserRestrictionOfPrecisionDecimal_IsASchemaError(string facets)
    {
        var schema = AssemblyFixture.WrapSchema(
            """
            <xs:simpleType name="b">
              <xs:restriction base="xs:precisionDecimal">
                <xs:totalDigits value="5"/><xs:maxScale value="2"/><xs:minScale value="2"/>
              </xs:restriction>
            </xs:simpleType>
            """ + $"<xs:simpleType name=\"d\"><xs:restriction base=\"t:b\">{facets}</xs:restriction></xs:simpleType>"
        );

        var exception = AssemblyFixture.Failure(() => AssemblyFixture.Build(schema));

        await Assert.That(exception.Issues.Any(i => i.Severity == IssueSeverity.Error)).IsTrue();
    }

    [Test]
    public async Task Build_ATighterRestrictionOfPrecisionDecimal_Builds()
    {
        var schema = AssemblyFixture.WrapSchema(
            """
            <xs:simpleType name="b">
              <xs:restriction base="xs:precisionDecimal"><xs:totalDigits value="5"/><xs:maxScale value="3"/></xs:restriction>
            </xs:simpleType>
            <xs:simpleType name="d">
              <xs:restriction base="t:b"><xs:totalDigits value="4"/><xs:maxScale value="2"/><xs:minScale value="1"/></xs:restriction>
            </xs:simpleType>
            """
        );

        await Assert.That(AssemblyFixture.Build(schema)).IsNotNull();
    }

    [Test]
    public async Task Build_ScaleFacetsOnDecimal_AreASchemaError()
    {
        var schema = AssemblyFixture.WrapSchema(
            "<xs:simpleType name=\"s\"><xs:restriction base=\"xs:decimal\"><xs:maxScale value=\"2\"/></xs:restriction></xs:simpleType>"
        );

        var exception = AssemblyFixture.Failure(() => AssemblyFixture.Build(schema));

        await Assert.That(exception.Issues.Any(i => i.Code == XsdRuleCodes.CosApplicableFacets)).IsTrue();
    }

    [Test]
    public async Task Build_Version10_PrecisionDecimal_StaysAnUnresolvedReference()
    {
        var schema = AssemblyFixture.WrapSchema("<xs:element name=\"e\" type=\"xs:precisionDecimal\"/>");

        var exception = AssemblyFixture.Failure(() => AssemblyFixture.Build(schema, XsdVersion.V10));

        await Assert.That(exception.Issues.Any(i => i.Code == XsdRuleCodes.SrcResolve)).IsTrue();
    }

    [Test]
    public async Task Validate_AttributeOfPrecisionDecimal_IsValidatedLikeAnElement()
    {
        var schema = AssemblyFixture.WrapSchema(
            "<xs:element name=\"a\"><xs:complexType><xs:attribute name=\"v\" type=\"xs:precisionDecimal\"/></xs:complexType></xs:element>"
        );
        var validator = AssemblyFixture.Build(schema);

        await Assert.That(AssemblyFixture.Run(validator, "<a xmlns=\"urn:t\" v=\"1.0e-3\"/>").IsValid).IsTrue();
        await Assert.That(AssemblyFixture.Run(validator, "<a xmlns=\"urn:t\" v=\"abc\"/>").IsValid).IsFalse();
    }

    [Test]
    [Arguments("<r xmlns=\"urn:t\"><v>1.0</v><v>2</v></r>", true)]
    [Arguments("<r xmlns=\"urn:t\"><v>1.0</v><v>1.00</v></r>", false)]
    [Arguments("<r xmlns=\"urn:t\"><v>0</v><v>-0</v></r>", false)]
    [Arguments("<r xmlns=\"urn:t\"><v>INF</v><v>-INF</v></r>", true)]
    public async Task Validate_UniqueComparesInTheValueSpace(string instance, bool expected)
    {
        var schema = AssemblyFixture.WrapSchema(
            """
            <xs:element name="r">
              <xs:complexType><xs:sequence><xs:element name="v" type="xs:precisionDecimal" maxOccurs="unbounded"/></xs:sequence></xs:complexType>
              <xs:unique name="u"><xs:selector xpath="t:v"/><xs:field xpath="."/></xs:unique>
            </xs:element>
            """
        );

        await Assert.That(AssemblyFixture.Run(AssemblyFixture.Build(schema), instance).IsValid).IsEqualTo(expected);
    }
}
