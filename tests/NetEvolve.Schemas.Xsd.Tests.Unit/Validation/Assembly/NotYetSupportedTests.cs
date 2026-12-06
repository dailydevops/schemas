namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Assembly;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xsd.Tests.Unit.Composition;
using NetEvolve.Schemas.Xsd.Validation.Assembly;
using NetEvolve.Schemas.Xsd.Versioning.Constructs;
using XsdVersion = NetEvolve.Schemas.Xml.Datatypes.Contracts.XsdVersion;

/// <summary>
/// Every XSD 1.1 construct of the table of #242 and the datatypes <c>xs:precisionDecimal</c> and <c>xs:error</c> are wired, so the
/// table of not-yet-supported constructs is empty (#1431); these tests pin that and the look-alike names that must not be reported.
/// </summary>
public class NotYetSupportedTests
{
    [Test]
    public async Task Table_EveryRowOfTheStrict10TableHasANotYetSupportedCounterpart()
    {
        var counterparts = Xsd11ConstructTable.Entries.Select(e => e.NotYetSupported.Code.Number).ToArray();

        // The assert element of a complex type, the assertion facet, the explicitTimezone facet, the override element, the type
        // alternative, the wildcard attributes notNamespace and notQName, the inheritable, xpathDefaultNamespace, defaultAttributes, and
        // defaultAttributesApply attributes, the local targetNamespace, and the openContent and defaultOpenContent elements are wired (XSD-78, #360, #1191, #1430, #1423, #1425, #1426, #1427, #1428, #1429, #1424), so they have no row any more.
        foreach (
            var entry in Strict10ConstructTable.Entries.Where(e =>
                e.IsAttribute
                    ? e.Name
                        is not (
                            "notNamespace"
                            or "notQName"
                            or "targetNamespace"
                            or "inheritable"
                            or "xpathDefaultNamespace"
                            or "defaultAttributes"
                            or "defaultAttributesApply"
                        )
                    : e.Name
                        is not (
                            "assert"
                            or "assertion"
                            or "explicitTimezone"
                            or "maxScale"
                            or "minScale"
                            or "override"
                            or "alternative"
                            or "openContent"
                            or "defaultOpenContent"
                        )
            )
        )
        {
            await Assert.That(counterparts).Contains(entry.Rule.Code.Number + 40);
        }

        await Assert.That(counterparts.Distinct().Count()).IsEqualTo(counterparts.Length);
        await Assert.That(counterparts).IsEmpty();
    }

    [Test]
    public async Task Build_Version10_ReportsTheStrictCodeAndNotTheNotYetSupportedCode()
    {
        const string body =
            "<xs:complexType name=\"c\"><xs:sequence><xs:any notQName=\"##defined\"/></xs:sequence></xs:complexType>";

        var exception = BuildFailure(body, "", XsdVersion.V10);

        await Assert.That(exception.Issues.Any(i => i.Code == XsdRuleCodes.Strict10NotQName)).IsTrue();
        await Assert.That(exception.Issues.Any(i => i.Code == XsdRuleCodes.NotYetSupportedNotQName)).IsFalse();
    }

    [Test]
    public async Task Build_Version11_WithoutAnyConstruct_Succeeds()
    {
        var validator = AssemblyFixture.Build(AssemblyFixture.Schema, XsdVersion.V11);

        await Assert.That(validator.Version).IsEqualTo(XsdVersion.V11);
    }

    [Test]
    public async Task Build_Version11_AnIncludedDocumentWithPrecisionDecimal_Builds(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var included = AssemblyFixture.WrapSchema(
            "<xs:simpleType name=\"s\"><xs:restriction base=\"xs:precisionDecimal\"/></xs:simpleType>"
        );
        var root = AssemblyFixture.WrapSchema("<xs:include schemaLocation=\"inc.xsd\"/>");
        var resolver = new MapResolver().Add("file:///inc.xsd", included);

        var validator = await SchemaValidator
            .ForXsd()
            .WithResolver(resolver)
            .AddSchema(root.AsMemory(), AssemblyFixture.SchemaId)
            .BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    public async Task Build_Version11_AQNameOfAnotherNamespaceNamedPrecisionDecimal_IsNotReported()
    {
        var schema = AssemblyFixture.WrapSchema(
            "<xs:simpleType name=\"precisionDecimal\"><xs:restriction base=\"xs:string\"/></xs:simpleType>"
                + "<xs:element name=\"e\" type=\"t:precisionDecimal\"/>"
        );

        var validator = AssemblyFixture.Build(schema, XsdVersion.V11);

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    public async Task Build_Version11_AQNameOfAnotherNamespaceNamedError_IsNotReported()
    {
        var schema = AssemblyFixture.WrapSchema(
            "<xs:simpleType name=\"error\"><xs:restriction base=\"xs:string\"/></xs:simpleType>"
                + "<xs:element name=\"e\" type=\"t:error\"/>"
        );

        var validator = AssemblyFixture.Build(schema, XsdVersion.V11);

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    public async Task Build_Version10_XsError_IsAnUnresolvedReferenceBecauseTheTypeIsXsd11()
    {
        var exception = BuildFailure("<xs:attribute name=\"a\" type=\"xs:error\"/>", "", XsdVersion.V10);

        await Assert.That(exception.Issues.Any(i => i.Code == XsdRuleCodes.SrcResolve)).IsTrue();
        await Assert.That(exception.Issues.Any(i => i.Code.Number == 4077)).IsFalse();
    }

    private static SchemaCompilationException BuildFailure(string body, string attributes, XsdVersion version) =>
        AssemblyFixture.Failure(() =>
            SchemaValidator
                .ForXsd()
                .WithVersion(version)
                .AddSchema(AssemblyFixture.WrapSchema(body, attributes).AsMemory(), AssemblyFixture.SchemaId)
                .Build()
        );
}
