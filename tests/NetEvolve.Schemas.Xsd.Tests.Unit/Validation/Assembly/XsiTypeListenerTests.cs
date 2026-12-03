namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Assembly;

using System;
using System.Linq;
using System.Threading.Tasks;
using XsdVersion = NetEvolve.Schemas.Xml.Datatypes.Contracts.XsdVersion;

/// <summary>
/// An instance whose <c>xsi:type</c> names a built-in ID, IDREF, IDREFS, ENTITY, or ENTITIES type that the schema never names still gets
/// the ID and entity checks (#898): the listeners are not created for the run up front, they join the run at the element whose
/// <c>xsi:type</c> asks for them.
/// </summary>
public class XsiTypeListenerTests
{
    private const string Open =
        "<r xmlns=\"urn:t\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">";

    // The schema names no ID, IDREF, ENTITY type: the items have no type, so xsi:type may name any simple type.
    private static readonly string Plain = AssemblyFixture.WrapSchema(
        "<xs:element name=\"r\"><xs:complexType><xs:sequence><xs:element name=\"x\" minOccurs=\"0\" maxOccurs=\"unbounded\"/></xs:sequence></xs:complexType></xs:element>"
    );

    private static string Items(string type, params string[] values) =>
        Open + string.Concat(values.Select(v => $"<x xsi:type=\"xs:{type}\">{v}</x>")) + "</r>";

    [Test]
    public async Task Validate_XsiTypeId_ChecksUniqueness()
    {
        var result = AssemblyFixture.Run(AssemblyFixture.Build(Plain, XsdVersion.V10), Items("ID", "a", "b", "a"));

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Count(i => i.Code == XsdRuleCodes.CvcId)).IsEqualTo(1);
    }

    [Test]
    public async Task Validate_XsiTypeId_ReportsTheLocationOfTheSecondElement()
    {
        var result = AssemblyFixture.Run(AssemblyFixture.Build(Plain, XsdVersion.V10), Items("ID", "a", "a"));

        var issue = result.Issues.Single(i => i.Code == XsdRuleCodes.CvcId);
        await Assert.That(issue.Location.Line).IsGreaterThan(0);
        await Assert.That(issue.Location.Column).IsGreaterThan(0);
    }

    [Test]
    public async Task Validate_XsiTypeId_DistinctValuesAreValid()
    {
        var result = AssemblyFixture.Run(Plain, Items("ID", "a", "b", "c"));

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_XsiTypeIdref_ReportsAnUnresolvedReference()
    {
        var result = AssemblyFixture.Run(Plain, Items("IDREF", "nope"));

        await Assert.That(result.Issues.Any(i => i.Code == XsdRuleCodes.CvcId)).IsTrue();
    }

    [Test]
    public async Task Validate_XsiTypeIdref_ResolvesAgainstAnXsiTypeId()
    {
        var instance =
            Open + "<x xsi:type=\"xs:ID\">a</x><x xsi:type=\"xs:IDREF\">a</x><x xsi:type=\"xs:IDREFS\">a a</x></r>";

        var result = AssemblyFixture.Run(Plain, instance);

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_XsiTypeIdref_ResolvesAForwardReference()
    {
        var instance = Open + "<x xsi:type=\"xs:IDREF\">a</x><x xsi:type=\"xs:ID\">a</x></r>";

        var result = AssemblyFixture.Run(Plain, instance);

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_XsiTypeIdrefs_ReportsEachMissingToken()
    {
        var instance = Open + "<x xsi:type=\"xs:ID\">a</x><x xsi:type=\"xs:IDREFS\">a b c</x></r>";

        var result = AssemblyFixture.Run(Plain, instance);

        await Assert.That(result.Issues.Count(i => i.Code == XsdRuleCodes.CvcId)).IsEqualTo(2);
    }

    [Test]
    public async Task Validate_XsiTypeOnTheRoot_IsChecked()
    {
        var schema = AssemblyFixture.WrapSchema("<xs:element name=\"r\"/>");
        var instance =
            "<r xmlns=\"urn:t\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:type=\"xs:IDREF\">missing</r>";

        var result = AssemblyFixture.Run(schema, instance);

        await Assert.That(result.Issues.Any(i => i.Code == XsdRuleCodes.CvcId)).IsTrue();
    }

    [Test]
    public async Task Validate_XsiTypeOfAPlainType_ChecksNothing()
    {
        var result = AssemblyFixture.Run(Plain, Items("NCName", "a", "a"));

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_SchemaThatNamesId_AndXsiTypeId_ReportsADuplicateOnce()
    {
        var schema = AssemblyFixture.WrapSchema(
            "<xs:element name=\"r\"><xs:complexType><xs:sequence><xs:element name=\"x\" minOccurs=\"0\" maxOccurs=\"unbounded\"/></xs:sequence><xs:attribute name=\"id\" type=\"xs:ID\"/></xs:complexType></xs:element>"
        );
        var instance =
            Open.Replace("<r ", "<r id=\"a\" ", StringComparison.Ordinal) + "<x xsi:type=\"xs:ID\">a</x></r>";

        var result = AssemblyFixture.Run(AssemblyFixture.Build(schema, XsdVersion.V10), instance);

        await Assert.That(result.Issues.Count(i => i.Code == XsdRuleCodes.CvcId)).IsEqualTo(1);
    }

    [Test]
    public async Task Validate_SecondRun_StartsWithoutTheIdsOfTheFirst()
    {
        var validator = AssemblyFixture.Build(Plain);

        var first = AssemblyFixture.Run(validator, Items("ID", "a"));
        var second = AssemblyFixture.Run(validator, Items("ID", "a"));

        await Assert.That(first.IsValid).IsTrue();
        await Assert.That(second.IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_XsiTypeEntity_RejectsAnUndeclaredEntity()
    {
        var result = AssemblyFixture.Run(Plain, Items("ENTITY", "pic"), dtd: true);

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task Validate_XsiTypeEntity_AcceptsADeclaredUnparsedEntity()
    {
        var instance =
            "<!DOCTYPE r [<!NOTATION gif SYSTEM \"image/gif\"><!ENTITY pic SYSTEM \"pic.gif\" NDATA gif>]>"
            + Items("ENTITY", "pic");

        var result = AssemblyFixture.Run(Plain, instance, dtd: true);

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_XsiTypeEntities_RejectsAnUndeclaredToken()
    {
        var instance =
            "<!DOCTYPE r [<!NOTATION gif SYSTEM \"image/gif\"><!ENTITY pic SYSTEM \"pic.gif\" NDATA gif>]>"
            + Items("ENTITIES", "pic other");

        var result = AssemblyFixture.Run(Plain, instance, dtd: true);

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task Validate_XsiTypeEntity_ChecksAfterAnEarlierElementWithoutXsiType()
    {
        var instance =
            "<!DOCTYPE r [<!NOTATION gif SYSTEM \"image/gif\"><!ENTITY pic SYSTEM \"pic.gif\" NDATA gif>]>"
            + Open
            + "<x>plain</x><x xsi:type=\"xs:ENTITY\">pic</x><x xsi:type=\"xs:ENTITY\">gone</x></r>";

        var result = AssemblyFixture.Run(Plain, instance, dtd: true);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Count).IsEqualTo(1);
    }
}
