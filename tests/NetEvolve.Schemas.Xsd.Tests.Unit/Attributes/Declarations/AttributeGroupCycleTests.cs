namespace NetEvolve.Schemas.Xsd.Tests.Unit.Attributes.Declarations;

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>Circular attribute group references: a schema error in XSD 1.0, allowed in XSD 1.1 (Structures 3.6.2.1, #1963).</summary>
public sealed class AttributeGroupCycleTests
{
    private const string Cycle =
        "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">"
        + "<xs:attributeGroup name=\"a\"><xs:attribute name=\"x\"/><xs:attributeGroup ref=\"b\"/></xs:attributeGroup>"
        + "<xs:attributeGroup name=\"b\"><xs:attribute name=\"y\"/><xs:attributeGroup ref=\"a\"/></xs:attributeGroup>"
        + "<xs:element name=\"e\"><xs:complexType><xs:attributeGroup ref=\"b\"/></xs:complexType></xs:element>"
        + "</xs:schema>";

    private const string Tail =
        "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">"
        + "<xs:attributeGroup name=\"a\"><xs:attribute name=\"x\"/><xs:attributeGroup ref=\"b\"/><xs:attributeGroup ref=\"t\"/></xs:attributeGroup>"
        + "<xs:attributeGroup name=\"b\"><xs:attribute name=\"y\"/><xs:attributeGroup ref=\"c\"/></xs:attributeGroup>"
        + "<xs:attributeGroup name=\"c\"><xs:attribute name=\"z\"/><xs:attributeGroup ref=\"a\"/></xs:attributeGroup>"
        + "<xs:attributeGroup name=\"t\"><xs:attribute name=\"w\"/></xs:attributeGroup>"
        + "<xs:attributeGroup name=\"self\"><xs:attribute name=\"s\"/><xs:attributeGroup ref=\"self\"/></xs:attributeGroup>"
        + "<xs:element name=\"e\"><xs:complexType><xs:attributeGroup ref=\"c\"/></xs:complexType></xs:element>"
        + "<xs:element name=\"f\"><xs:complexType><xs:attributeGroup ref=\"self\"/></xs:complexType></xs:element>"
        + "</xs:schema>";

    private const string Wildcards =
        "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">"
        + "<xs:attributeGroup name=\"a\"><xs:attributeGroup ref=\"b\"/><xs:anyAttribute namespace=\"##any\" processContents=\"lax\"/></xs:attributeGroup>"
        + "<xs:attributeGroup name=\"b\"><xs:attributeGroup ref=\"a\"/><xs:anyAttribute namespace=\"##local\" processContents=\"lax\"/></xs:attributeGroup>"
        + "<xs:element name=\"e\"><xs:complexType><xs:attributeGroup ref=\"a\"/></xs:complexType></xs:element>"
        + "</xs:schema>";

    private const string Clash =
        "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">"
        + "<xs:attributeGroup name=\"a\"><xs:attribute name=\"x\" type=\"xs:int\"/><xs:attributeGroup ref=\"b\"/></xs:attributeGroup>"
        + "<xs:attributeGroup name=\"b\"><xs:attribute name=\"x\" type=\"xs:string\"/><xs:attributeGroup ref=\"a\"/></xs:attributeGroup>"
        + "<xs:element name=\"e\"><xs:complexType><xs:attributeGroup ref=\"a\"/></xs:complexType></xs:element>"
        + "</xs:schema>";

    private static async Task<IXsdValidator> BuildAsync(string schema, XsdVersion version, CancellationToken token) =>
        await SchemaValidator
            .ForXsd()
            .WithVersion(version)
            .AddSchema(schema.AsMemory(), "urn:test:cycle.xsd")
            .BuildAsync(token);

    [Test]
    public async Task Build_ACycleOfAttributeGroups_IsASchemaErrorInXsd10(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var thrown = await Assert.ThrowsAsync<SchemaCompilationException>(async () =>
            _ = await BuildAsync(Cycle, XsdVersion.V10, cancellationToken)
        );

        await Assert.That(thrown!.Issues.Any(i => i.Code == XsdRuleCodes.SrcAttributeGroup)).IsTrue();
    }

    [Test]
    public async Task Build_ACycleOfAttributeGroups_IsValidInXsd11AndBothGroupsCarryAllUses(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await BuildAsync(Cycle, XsdVersion.V11, cancellationToken);

        var both = validator.Validate("<e x=\"1\" y=\"2\"/>".AsSpan(), "urn:test:i.xml", cancellationToken);
        var unknown = validator.Validate("<e x=\"1\" y=\"2\" z=\"3\"/>".AsSpan(), "urn:test:i.xml", cancellationToken);

        await Assert.That(both.IsValid).IsTrue();
        await Assert.That(unknown.IsValid).IsFalse();
    }

    [Test]
    public async Task Build_ACycleWithATailAndASelfReference_CollectsEveryReachedUse(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await BuildAsync(Tail, XsdVersion.V11, cancellationToken);

        var all = validator.Validate(
            "<e x=\"1\" y=\"2\" z=\"3\" w=\"4\"/>".AsSpan(),
            "urn:test:i.xml",
            cancellationToken
        );
        var self = validator.Validate("<f s=\"1\"/>".AsSpan(), "urn:test:i.xml", cancellationToken);
        var other = validator.Validate("<f s=\"1\" x=\"1\"/>".AsSpan(), "urn:test:i.xml", cancellationToken);

        await Assert.That(all.IsValid).IsTrue();
        await Assert.That(self.IsValid).IsTrue();
        await Assert.That(other.IsValid).IsFalse();
    }

    [Test]
    public async Task Build_ACycleWithWildcards_IntersectsTheWildcardsOfTheWholeCycle(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await BuildAsync(Wildcards, XsdVersion.V11, cancellationToken);

        var local = validator.Validate("<e q=\"1\"/>".AsSpan(), "urn:test:i.xml", cancellationToken);
        var qualified = validator.Validate(
            "<e xmlns:p=\"urn:p\" p:q=\"1\"/>".AsSpan(),
            "urn:test:i.xml",
            cancellationToken
        );

        await Assert.That(local.IsValid).IsTrue();
        await Assert.That(qualified.IsValid).IsFalse();
    }

    [Test]
    public async Task Build_ACycleWhoseMembersDeclareOneNameTwice_ReportsTheClash(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var thrown = await Assert.ThrowsAsync<SchemaCompilationException>(async () =>
            _ = await BuildAsync(Clash, XsdVersion.V11, cancellationToken)
        );

        await Assert.That(thrown!.Issues.Any(i => i.Code == XsdRuleCodes.AgPropsCorrect)).IsTrue();
        await Assert.That(thrown.Issues.Any(i => i.Code == XsdRuleCodes.SrcAttributeGroup)).IsFalse();
    }
}
