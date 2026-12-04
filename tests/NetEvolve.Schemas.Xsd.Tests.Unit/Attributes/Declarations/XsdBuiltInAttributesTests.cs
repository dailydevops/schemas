namespace NetEvolve.Schemas.Xsd.Tests.Unit.Attributes.Declarations;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Attributes.Declarations;
using NetEvolve.Schemas.Xsd.Tests.Unit.Composition;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>The attributes of the XML and XML Schema instance namespaces are declared implicitly (#1676).</summary>
public sealed class XsdBuiltInAttributesTests
{
    private const string Xml = "http://www.w3.org/XML/1998/namespace";
    private const string Xsi = "http://www.w3.org/2001/XMLSchema-instance";

    private const string Root =
        "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">"
        + "<xs:element name=\"e\"><xs:complexType>"
        + "<xs:attribute ref=\"xml:base\"/><xs:attribute ref=\"xml:id\"/><xs:attribute ref=\"xml:lang\"/><xs:attribute ref=\"xml:space\"/>"
        + "<xs:attribute ref=\"xsi:type\"/><xs:attribute ref=\"xsi:nil\"/>"
        + "<xs:attribute ref=\"xsi:schemaLocation\"/><xs:attribute ref=\"xsi:noNamespaceSchemaLocation\"/>"
        + "</xs:complexType></xs:element></xs:schema>";

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Compile_ReferenceWithoutImport_Resolves(XsdVersion version)
    {
        var compilation = Compile(Root, version);

        await Assert.That(compilation.IsValid).IsTrue();
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Validate_ImplicitTypes_AcceptAndRejectValues(
        XsdVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var validator = await SchemaValidator
            .ForXsd()
            .WithVersion(version)
            .AddSchema(Root.AsMemory(), "urn:test:a.xsd")
            .BuildAsync(cancellationToken);

        static string Doc(string attributes) => "<e " + attributes + "/>";

        string[] valid =
        [
            "xml:lang=\"\"",
            "xml:lang=\"en-US\"",
            "xml:space=\"preserve\"",
            "xml:base=\"a/b\"",
            "xml:id=\"i1\"",
            "xmlns:xsi=\"" + Xsi + "\" xsi:schemaLocation=\"urn:a a.xsd urn:b b.xsd\"",
            "xmlns:xsi=\"" + Xsi + "\" xsi:noNamespaceSchemaLocation=\"a.xsd\"",
        ];
        string[] invalid = ["xml:lang=\"not a lang\"", "xml:space=\"other\"", "xml:id=\"1x\""];

        foreach (var attributes in valid)
        {
            var result = validator.Validate(Doc(attributes).AsSpan(), "urn:test:i.xml", cancellationToken);
            await Assert.That(result.IsValid).IsTrue().Because(attributes);
        }

        foreach (var attributes in invalid)
        {
            var result = validator.Validate(Doc(attributes).AsSpan(), "urn:test:i.xml", cancellationToken);
            await Assert.That(result.IsValid).IsFalse().Because(attributes);
        }
    }

    [Test]
    public async Task Validate_RequiredAndDefaultedXsiUse_IsSatisfiedByTheInstanceAttributeAndNeverDefaulted(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string schema =
            "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">"
            + "<xs:element name=\"r\"><xs:complexType><xs:attribute ref=\"xsi:noNamespaceSchemaLocation\" use=\"required\"/></xs:complexType></xs:element>"
            + "<xs:element name=\"d\"><xs:complexType><xs:attribute ref=\"xsi:type\" default=\"xs:date\"/></xs:complexType></xs:element>"
            + "</xs:schema>";
        var validator = await SchemaValidator
            .ForXsd()
            .AddSchema(schema.AsMemory(), "urn:test:a.xsd")
            .BuildAsync(cancellationToken);
        var ns = " xmlns:xsi=\"" + Xsi + "\"";

        var present = validator.Validate(
            ("<r" + ns + " xsi:noNamespaceSchemaLocation=\"a.xsd\"/>").AsSpan(),
            "urn:test:i.xml",
            cancellationToken
        );
        var missing = validator.Validate("<r/>".AsSpan(), "urn:test:i.xml", cancellationToken);
        var defaulted = validator.Validate("<d/>".AsSpan(), "urn:test:i.xml", cancellationToken);

        await Assert.That(present.IsValid).IsTrue();
        await Assert.That(missing.IsValid).IsFalse();
        await Assert.That(defaulted.IsValid).IsTrue();
    }

    [Test]
    public async Task Compile_ExplicitImportOfTheXmlNamespace_WinsWithoutDuplicate()
    {
        var resolver = new MapResolver().Add(
            "file:///xml.xsd",
            "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" targetNamespace=\""
                + Xml
                + "\"><xs:attribute name=\"lang\" type=\"xs:string\"/></xs:schema>"
        );
        var schema =
            "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">"
            + "<xs:import namespace=\""
            + Xml
            + "\" schemaLocation=\"xml.xsd\"/>"
            + "<xs:element name=\"e\"><xs:complexType><xs:attribute ref=\"xml:lang\"/></xs:complexType></xs:element></xs:schema>";

        var compilation = Compile(schema, XsdVersion.V10, resolver);

        await Assert.That(compilation.IsValid).IsTrue();
    }

    [Test]
    public async Task Find_NameOutsideTheImplicitSet_IsNull()
    {
        await Assert.That(XsdBuiltInAttributes.Find(XsdVersion.V10, new XPathQName(Xml, "other"))).IsNull();
        await Assert.That(XsdBuiltInAttributes.Find(XsdVersion.V11, new XPathQName(Xsi, "type"))).IsNotNull();
    }
}
