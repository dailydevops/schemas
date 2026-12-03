namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Core;

using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>
/// An instance value of a type that restricts <c>QName</c> or <c>NOTATION</c> by <c>enumeration</c> is resolved with the namespace
/// declarations in scope and compared to the listed names by expanded name, not by prefix (Datatypes 1.0, 4.3.5).
/// </summary>
public class QNameEnumerationInstanceTests
{
    private const string Notations =
        "<xs:notation name=\"png\" public=\"p\"/><xs:notation name=\"jpeg\" public=\"j\"/>";

    private static SimpleTypeDefinition Type(string body, string name)
    {
        var compilation = Compile(Schema(body));

        return Get<SimpleTypeDefinition>(compilation, XsdComponentKind.SimpleType, name);
    }

    private static SchemaFixture ElementOf(SimpleTypeDefinition type)
    {
        var schema = new SchemaFixture();
        schema.Global("r", type);
        return schema;
    }

    private static string Restriction(string name, string baseType, params string[] values) =>
        $"<xs:simpleType name=\"{name}\"><xs:restriction base=\"{baseType}\">"
        + string.Concat(values.Select(v => $"<xs:enumeration value=\"{v}\"/>"))
        + "</xs:restriction></xs:simpleType>";

    [Test]
    [Arguments("<r xmlns:p=\"urn:t\">p:a</r>", true)]
    [Arguments("<r xmlns:q=\"urn:t\"> q:b\n</r>", true)]
    [Arguments("<r xmlns:p=\"urn:t\">p:c</r>", false)]
    [Arguments("<r xmlns:t=\"urn:other\">t:a</r>", false)]
    [Arguments("<r>a</r>", false)]
    public async Task QName_InstanceValue_IsComparedByExpandedName(string xml, bool valid)
    {
        var type = Type(Restriction("b", "xs:QName", "t:a", "t:b"), "b");

        var issues = ValidationHarness.Run(ElementOf(type), xml);

        await Assert.That(issues.Count).IsEqualTo(valid ? 0 : 1);
        if (!valid)
        {
            await Assert.That(issues[0].Code).IsEqualTo(ValidationHarness.Code("cvc-enumeration-valid"));
        }
    }

    [Test]
    [Arguments("<r xmlns:p=\"urn:t\">p:png</r>", true)]
    [Arguments("<r xmlns:p=\"urn:t\">p:jpeg</r>", true)]
    [Arguments("<r xmlns:p=\"urn:other\">p:png</r>", false)]
    [Arguments("<r xmlns:p=\"urn:t\">p:gif</r>", false)]
    public async Task Notation_InstanceValue_IsComparedByExpandedName(string xml, bool valid)
    {
        var type = Type(Notations + Restriction("b", "xs:NOTATION", "t:png", "t:jpeg"), "b");

        var issues = ValidationHarness.Run(ElementOf(type), xml);

        await Assert.That(issues.Count).IsEqualTo(valid ? 0 : 1);
        if (!valid)
        {
            await Assert.That(issues[0].Code).IsEqualTo(ValidationHarness.Code("cvc-enumeration-valid"));
        }
    }

    [Test]
    [Arguments("<r xmlns:p=\"urn:t\">p:a</r>", true)]
    [Arguments("<r xmlns:p=\"urn:t\">p:b</r>", false)]
    public async Task QName_RestrictionOfARestriction_AppliesTheNarrowerEnumeration(string xml, bool valid)
    {
        var type = Type(Restriction("b", "xs:QName", "t:a", "t:b") + Restriction("d", "t:b", "t:a"), "d");

        var issues = ValidationHarness.Run(ElementOf(type), xml);

        await Assert.That(issues.Count).IsEqualTo(valid ? 0 : 1);
    }

    [Test]
    public async Task QName_ListOfAnEnumeratedType_IsCheckedItemByItem()
    {
        var type = Type(
            Restriction("b", "xs:QName", "t:a", "t:b")
                + "<xs:simpleType name=\"l\"><xs:list itemType=\"t:b\"/></xs:simpleType>",
            "l"
        );

        var valid = ValidationHarness.Run(ElementOf(type), "<r xmlns:p=\"urn:t\">p:a p:b</r>");
        var invalid = ValidationHarness.Run(ElementOf(type), "<r xmlns:p=\"urn:t\">p:a p:c</r>");

        await Assert.That(valid.Count).IsEqualTo(0);
        await Assert.That(invalid.Count).IsEqualTo(1);
        await Assert.That(invalid[0].Code).IsEqualTo(ValidationHarness.Code("cvc-enumeration-valid"));
    }

    [Test]
    [Arguments("<r xmlns:p=\"urn:t\">p:a</r>", true)]
    [Arguments("<r xmlns:p=\"urn:t\">p:b</r>", true)]
    [Arguments("<r xmlns:p=\"urn:t\">p:c</r>", false)]
    public async Task QName_UnionOfEnumeratedMembers_AcceptsAValueOfAnyMember(string xml, bool valid)
    {
        var type = Type(
            Restriction("m1", "xs:QName", "t:a")
                + Restriction("m2", "xs:QName", "t:b")
                + "<xs:simpleType name=\"u\"><xs:union memberTypes=\"t:m1 t:m2\"/></xs:simpleType>",
            "u"
        );

        var issues = ValidationHarness.Run(ElementOf(type), xml);

        await Assert.That(issues.Count).IsEqualTo(valid ? 0 : 1);
    }

    [Test]
    public async Task QName_UnboundPrefix_IsStillReportedAsAnUnresolvedValue()
    {
        var type = Type(Restriction("b", "xs:QName", "t:a"), "b");

        var issues = ValidationHarness.Run(ElementOf(type), "<r>p:a</r>");

        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Code).IsEqualTo(ValidationHarness.Code("cvc-resolve-instance"));
    }
}
