namespace NetEvolve.Schemas.Xsd.Tests.Unit.ConditionalInclusion;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xsd.Tests.Unit.Composition;
using NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Assembly;
using XsdVersion = NetEvolve.Schemas.Xml.Datatypes.Contracts.XsdVersion;

/// <summary>
/// The conditional inclusion of XSD 1.1 Part 1, section 4.2.2, is applied to every schema document before the construct gate and the
/// compile steps see it (XSD-78, #1422); strict 1.0 does not apply the <c>vc:</c> attributes.
/// </summary>
public class PipelineWiringTests
{
    private const string Vc = "xmlns:vc=\"http://www.w3.org/2007/XMLSchema-versioning\"";

    private static string Schema(string body) => AssemblyFixture.WrapSchema(body, Vc);

    [Test]
    public async Task Build_ConstructInsideExcludedBlock_YieldsNoNotYetSupportedError()
    {
        var schema = Schema("<xs:element name=\"e\" type=\"xs:error\" vc:maxVersion=\"1.0\"/>");

        await Assert.That(AssemblyFixture.Build(schema)).IsNotNull();
    }

    [Test]
    public async Task Build_ConstructInsideIncludedBlock_StillYieldsTheNotYetSupportedError()
    {
        var schema = Schema("<xs:element name=\"e\" type=\"xs:error\" vc:minVersion=\"1.0\"/>");

        var exception = AssemblyFixture.Failure(() => AssemblyFixture.Build(schema));

        await Assert.That(exception.Issues.Any(i => i.Code == XsdRuleCodes.NotYetSupportedError)).IsTrue();
    }

    [Test]
    public async Task Build_ElementExcludedUnderVersion11_IsRemovedBeforeCompilation()
    {
        // Without the removal the second declaration is a duplicate component.
        var schema = Schema(
            "<xs:element name=\"e\" type=\"xs:string\"/><xs:element name=\"e\" type=\"xs:int\" vc:minVersion=\"1.2\"/>"
        );

        var validator = AssemblyFixture.Build(schema);

        await Assert.That(AssemblyFixture.Run(validator, "<e xmlns=\"urn:t\">abc</e>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("minVersion", "1.2", true)]
    [Arguments("minVersion", "1.1", false)]
    [Arguments("maxVersion", "1.1", true)]
    [Arguments("maxVersion", "1.2", false)]
    [Arguments("typeAvailable", "xs:precisionDecimal", true)]
    [Arguments("typeAvailable", "xs:string", false)]
    [Arguments("typeUnavailable", "xs:string", true)]
    [Arguments("typeUnavailable", "xs:precisionDecimal", false)]
    [Arguments("facetAvailable", "xs:noSuchFacet", true)]
    [Arguments("facetAvailable", "xs:length", false)]
    [Arguments("facetUnavailable", "xs:length", true)]
    [Arguments("facetUnavailable", "xs:noSuchFacet", false)]
    public async Task Build_VcAttribute_DecidesInclusionAgainstVersionAndRegistry(
        string attribute,
        string value,
        bool excluded
    )
    {
        ArgumentNullException.ThrowIfNull(attribute);
        ArgumentNullException.ThrowIfNull(value);

        // An excluded second declaration disappears; a kept one is a duplicate component.
        var schema = Schema(
            "<xs:element name=\"e\" type=\"xs:string\"/><xs:element name=\"e\" type=\"xs:string\" vc:"
                + attribute
                + "=\""
                + value
                + "\"/>"
        );

        if (excluded)
        {
            await Assert.That(AssemblyFixture.Build(schema)).IsNotNull();
        }
        else
        {
            var exception = AssemblyFixture.Failure(() => AssemblyFixture.Build(schema));
            await Assert.That(exception.Issues.Any(i => i.Code == XsdRuleCodes.SchPropsCorrect)).IsTrue();
        }
    }

    [Test]
    public async Task Build_StrictVersion10_DoesNotApplyTheVcAttributes()
    {
        var schema = Schema(
            "<xs:element name=\"e\" type=\"xs:string\"/><xs:element name=\"e\" type=\"xs:string\" vc:minVersion=\"1.2\"/>"
        );

        var exception = AssemblyFixture.Failure(() => AssemblyFixture.Build(schema, XsdVersion.V10));

        await Assert.That(exception.Issues.Any(i => i.Code == XsdRuleCodes.SchPropsCorrect)).IsTrue();
    }

    [Test]
    public async Task Build_ExcludedIncludeIsNotLoaded(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var root = Schema("<xs:include schemaLocation=\"missing.xsd\" vc:maxVersion=\"1.0\"/>");

        var validator = await SchemaValidator
            .ForXsd()
            .WithResolver(new MapResolver())
            .AddSchema(root.AsMemory(), AssemblyFixture.SchemaId)
            .BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    public async Task Build_ExcludedBlockOfAnIncludedDocument_IsRemoved(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var included = Schema("<xs:element name=\"e\" type=\"xs:error\" vc:maxVersion=\"1.0\"/>");
        var root = Schema("<xs:include schemaLocation=\"inc.xsd\"/>");
        var resolver = new MapResolver().Add("file:///inc.xsd", included);

        var validator = await SchemaValidator
            .ForXsd()
            .WithResolver(resolver)
            .AddSchema(root.AsMemory(), AssemblyFixture.SchemaId)
            .BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }
}
