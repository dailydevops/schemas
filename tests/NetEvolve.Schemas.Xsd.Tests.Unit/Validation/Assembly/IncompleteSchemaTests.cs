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

    private static string Instance(string name) => $"<{name} xmlns=\"urn:t\">3</{name}>";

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

    private static string Wrap(string body) =>
        AssemblyFixture.WrapSchema(
            $"<xs:element name=\"good\" type=\"xs:integer\"/><xs:element name=\"bad\" type=\"t:outer\"/>{body}"
        );

    [Test]
    [Arguments(
        "<xs:simpleType name=\"outer\"><xs:union memberTypes=\"t:absent\"><xs:simpleType><xs:restriction base=\"xs:int\"/></xs:simpleType></xs:union></xs:simpleType>"
    )]
    [Arguments(
        "<xs:simpleType name=\"outer\"><xs:union memberTypes=\"t:absent t:inner\"/></xs:simpleType><xs:simpleType name=\"inner\"><xs:restriction base=\"xs:int\"/></xs:simpleType>"
    )]
    [Arguments(
        "<xs:simpleType name=\"outer\"><xs:restriction base=\"t:inner\"/></xs:simpleType><xs:simpleType name=\"inner\"><xs:list itemType=\"t:absent\"/></xs:simpleType>"
    )]
    [Arguments(
        "<xs:simpleType name=\"outer\"><xs:list itemType=\"t:inner\"/></xs:simpleType><xs:simpleType name=\"inner\"><xs:union memberTypes=\"xs:int t:absent\"/></xs:simpleType>"
    )]
    [Arguments(
        "<xs:simpleType name=\"outer\"><xs:union memberTypes=\"xs:int t:inner\"/></xs:simpleType><xs:simpleType name=\"inner\"><xs:list itemType=\"t:absent\"/></xs:simpleType>"
    )]
    public async Task Validate_TypeThatDependsOnAnAbsentType_IsInvalidOnlyWhenUsed(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var validator = AssemblyFixture.Build(Wrap(body), XsdVersion.V10);

        await Assert.That(AssemblyFixture.Run(validator, Instance("good")).IsValid).IsTrue();
        await Assert.That(AssemblyFixture.Run(validator, Instance("bad")).IsValid).IsFalse();
    }

    [Test]
    public async Task Validate_AttributeOfATypeThatDependsOnAnAbsentType_IsInvalid()
    {
        var validator = AssemblyFixture.Build(
            AssemblyFixture.WrapSchema(
                "<xs:element name=\"bad\"><xs:complexType><xs:attribute name=\"a\" type=\"t:inner\"/></xs:complexType></xs:element>"
                    + "<xs:simpleType name=\"inner\"><xs:list itemType=\"t:absent\"/></xs:simpleType>"
            ),
            XsdVersion.V10
        );

        await Assert.That(AssemblyFixture.Run(validator, "<bad xmlns=\"urn:t\" a=\"1\"/>").IsValid).IsFalse();
        await Assert.That(AssemblyFixture.Run(validator, "<bad xmlns=\"urn:t\"/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("<xs:list itemType=\"o:absent\"/>")]
    [Arguments("<xs:union memberTypes=\"xs:int o:absent\"/>")]
    [Arguments("<xs:restriction base=\"o:absent\"/>")]
    public async Task Compile_SimpleTypeWithAnUndeclaredTypeOfANamespaceThatIsNotImported_StaysAnError(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var schema = AssemblyFixture.WrapSchema(
            $"<xs:simpleType name=\"s\" xmlns:o=\"urn:other\">{content}</xs:simpleType>"
        );

        await Assert.That(() => Build(schema)).Throws<SchemaCompilationException>();
    }

    [Test]
    [Arguments(
        XsdVersion.V10,
        "<xs:element name=\"bad\"><xs:complexType><xs:attribute ref=\"t:absent\"/></xs:complexType></xs:element>"
    )]
    [Arguments(
        XsdVersion.V10,
        "<xs:element name=\"bad\"><xs:complexType><xs:attributeGroup ref=\"t:absent\"/></xs:complexType></xs:element>"
    )]
    [Arguments(
        XsdVersion.V10,
        "<xs:element name=\"bad\"><xs:complexType><xs:group ref=\"t:absent\"/></xs:complexType></xs:element>"
    )]
    [Arguments(XsdVersion.V10, "<xs:simpleType name=\"bad\"><xs:restriction base=\"t:absent\"/></xs:simpleType>")]
    [Arguments(
        XsdVersion.V10,
        "<xs:complexType name=\"bad\"><xs:complexContent><xs:extension base=\"t:absent\"/></xs:complexContent></xs:complexType>"
    )]
    [Arguments(
        XsdVersion.V11,
        "<xs:element name=\"bad\"><xs:complexType><xs:attribute ref=\"t:absent\"/></xs:complexType></xs:element>"
    )]
    [Arguments(
        XsdVersion.V11,
        "<xs:element name=\"bad\"><xs:complexType><xs:attributeGroup ref=\"t:absent\"/></xs:complexType></xs:element>"
    )]
    [Arguments(
        XsdVersion.V11,
        "<xs:element name=\"bad\"><xs:complexType><xs:group ref=\"t:absent\"/></xs:complexType></xs:element>"
    )]
    [Arguments(XsdVersion.V11, "<xs:simpleType name=\"bad\"><xs:restriction base=\"t:absent\"/></xs:simpleType>")]
    public async Task Compile_AbsentAttributeGroupModelGroupOrBaseType_StaysAnError(XsdVersion version, string body)
    {
        ArgumentNullException.ThrowIfNull(body);

        await Assert
            .That(() => AssemblyFixture.Build(AssemblyFixture.WrapSchema(body), version))
            .Throws<SchemaCompilationException>();
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Validate_XmlNamespaceAttributes_NeedNoDeclaration(XsdVersion version)
    {
        var validator = AssemblyFixture.Build(
            AssemblyFixture.WrapSchema(
                "<xs:element name=\"e\"><xs:complexType><xs:attribute ref=\"xml:base\"/><xs:attribute ref=\"xml:lang\"/><xs:attribute ref=\"xml:space\"/></xs:complexType></xs:element>"
            ),
            version
        );

        await Assert
            .That(
                AssemblyFixture
                    .Run(validator, "<e xmlns=\"urn:t\" xml:lang=\"en\" xml:space=\"preserve\" xml:base=\"a\"/>")
                    .IsValid
            )
            .IsTrue();
    }

    // Structures 1.0, 5.3: a simple type that depends on an absent type leaves the schema usable below a simpleContent derivation too;
    // only the use of the type is invalid. The restriction needs a complex base type (src-ct.2).
    private const string SimpleContentSchema =
        "<xs:element name=\"good\" type=\"xs:integer\"/><xs:element name=\"bad\" type=\"t:c\"/>"
        + "<xs:complexType name=\"b\"><xs:simpleContent><xs:extension base=\"t:inner\"/></xs:simpleContent></xs:complexType>"
        + "<xs:simpleType name=\"inner\"><xs:list itemType=\"t:absent\"/></xs:simpleType>";

    [Test]
    [Arguments("<xs:extension base=\"t:inner\"/>")]
    [Arguments("<xs:extension base=\"t:b\"/>")]
    [Arguments("<xs:restriction base=\"t:b\"/>")]
    [Arguments("<xs:restriction base=\"t:b\"><xs:maxLength value=\"3\"/></xs:restriction>")]
    public async Task Validate_ComplexTypeWithSimpleContentOverAnAbsentType_IsInvalidOnlyWhereUsed(string derivation)
    {
        ArgumentNullException.ThrowIfNull(derivation);
        var validator = Build(
            AssemblyFixture.WrapSchema(
                SimpleContentSchema
                    + "<xs:complexType name=\"c\"><xs:simpleContent>"
                    + derivation
                    + "</xs:simpleContent></xs:complexType>"
            )
        );

        await Assert.That(AssemblyFixture.Run(validator, "<good xmlns=\"urn:t\">1</good>").IsValid).IsTrue();
        await Assert.That(AssemblyFixture.Run(validator, "<bad xmlns=\"urn:t\">a</bad>").IsValid).IsFalse();
    }

    [Test]
    public async Task Compile_SimpleContentRestrictionOfASimpleType_StaysAnError() =>
        await Assert
            .That(() =>
                Build(
                    AssemblyFixture.WrapSchema(
                        "<xs:complexType name=\"c\"><xs:simpleContent><xs:restriction base=\"xs:string\"/></xs:simpleContent></xs:complexType>"
                    )
                )
            )
            .Throws<SchemaCompilationException>();

    [Test]
    [Arguments("<xs:extension base=\"t:inner\"/>")]
    [Arguments("<xs:restriction base=\"t:b\"/>")]
    public async Task Compile_ComplexTypeWithSimpleContentOverAnAbsentTypeInXsd11_StaysAnError(string derivation)
    {
        ArgumentNullException.ThrowIfNull(derivation);
        var schema = AssemblyFixture.WrapSchema(
            SimpleContentSchema
                + "<xs:complexType name=\"c\"><xs:simpleContent>"
                + derivation
                + "</xs:simpleContent></xs:complexType>"
        );

        await Assert.That(() => AssemblyFixture.Build(schema, XsdVersion.V11)).Throws<SchemaCompilationException>();
    }

    private static IXsdValidator Build(string schema) => AssemblyFixture.Build(schema, XsdVersion.V10);
}
