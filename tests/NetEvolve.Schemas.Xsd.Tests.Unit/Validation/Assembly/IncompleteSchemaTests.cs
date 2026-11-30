namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Assembly;

using System.Linq;
using System.Threading.Tasks;
using XsdVersion = NetEvolve.Schemas.Xml.Datatypes.Contracts.XsdVersion;

/// <summary>A schema with a reference to a component that no document declares compiles; only the use of the missing component is invalid (Structures 1.0, 5.3).</summary>
public class IncompleteSchemaTests
{
    private static readonly string TypeSchema = AssemblyFixture.WrapSchema(
        """
        <xs:element name="good" type="xs:integer"/>
        <xs:element name="bad" type="t:absent"/>
        """
    );

    private static readonly string ListSchema = AssemblyFixture.WrapSchema(
        """
        <xs:element name="good" type="xs:integer"/>
        <xs:element name="bad" type="t:list"/>
        <xs:simpleType name="list"><xs:list itemType="t:absent"/></xs:simpleType>
        """
    );

    private static readonly string UnionSchema = AssemblyFixture.WrapSchema(
        """
        <xs:element name="good" type="xs:integer"/>
        <xs:element name="bad" type="t:union"/>
        <xs:simpleType name="union"><xs:union memberTypes="xs:int t:absent"/></xs:simpleType>
        """
    );

    private static readonly string HeadSchema = AssemblyFixture.WrapSchema(
        """
        <xs:element name="good" type="xs:integer"/>
        <xs:element name="bad" substitutionGroup="t:rotten"/>
        """
    );

    private static string Instance(string name) => "<" + name + " xmlns=\"urn:t\">3</" + name + ">";

    [Test]
    [Arguments(XsdVersion.V10)]
    public async Task Compile_ElementWithAnUndeclaredType_Succeeds(XsdVersion version)
    {
        var validator = AssemblyFixture.Build(TypeSchema, version);

        await Assert.That(AssemblyFixture.Run(validator, Instance("good")).IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_ElementWithAnUndeclaredType_ReportsTheName()
    {
        var result = AssemblyFixture.Run(AssemblyFixture.Build(TypeSchema, XsdVersion.V10), Instance("bad"));

        await Assert.That(result.IsValid).IsFalse();
        await Assert
            .That(result.Issues.Any(i => i.Message.Contains("absent", System.StringComparison.Ordinal)))
            .IsTrue();
    }

    [Test]
    public async Task Validate_ElementWithAListOfAnUndeclaredItemType_IsInvalidOnlyWhenUsed()
    {
        var validator = AssemblyFixture.Build(ListSchema, XsdVersion.V10);

        await Assert.That(AssemblyFixture.Run(validator, Instance("good")).IsValid).IsTrue();
        await Assert.That(AssemblyFixture.Run(validator, Instance("bad")).IsValid).IsFalse();
    }

    [Test]
    public async Task Validate_ElementWithAUnionOfAnUndeclaredMemberType_IsInvalidOnlyWhenUsed()
    {
        var validator = AssemblyFixture.Build(UnionSchema, XsdVersion.V10);

        await Assert.That(AssemblyFixture.Run(validator, Instance("good")).IsValid).IsTrue();
        await Assert.That(AssemblyFixture.Run(validator, Instance("bad")).IsValid).IsFalse();
    }

    [Test]
    public async Task Validate_ElementWithAnUndeclaredSubstitutionGroupHead_IsValid()
    {
        var validator = AssemblyFixture.Build(HeadSchema, XsdVersion.V10);

        await Assert.That(AssemblyFixture.Run(validator, Instance("bad")).IsValid).IsTrue();
    }

    [Test]
    public async Task Compile_ElementWithAnUndeclaredTypeInAnotherNamespace_StaysAnError()
    {
        var schema = AssemblyFixture.WrapSchema("<xs:element name=\"bad\" type=\"o:absent\" xmlns:o=\"urn:other\"/>");

        await Assert.That(() => Build(schema)).Throws<SchemaCompilationException>();
    }

    [Test]
    public async Task Compile_ElementWithAnUndeclaredTypeInXsd11_StaysAnError() =>
        await Assert.That(() => AssemblyFixture.Build(TypeSchema, XsdVersion.V11)).Throws<SchemaCompilationException>();

    [Test]
    public async Task Compile_UnionWithAnUndeclaredTypeOfTheSchemaNamespace_StaysAnError()
    {
        var schema = AssemblyFixture.WrapSchema(
            "<xs:simpleType name=\"u\"><xs:union memberTypes=\"xs:int xs:timeDuration\"/></xs:simpleType>"
        );

        await Assert.That(() => Build(schema)).Throws<SchemaCompilationException>();
    }

    private static IXsdValidator Build(string schema) => AssemblyFixture.Build(schema, XsdVersion.V10);
}
