namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Compilation;
using NetEvolve.Schemas.Xsd.Diagnostics;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>
/// The restriction of a content model is checked by content model subsumption in XSD 1.1 (Structures 1.1, 3.4.6.4,
/// <c>cos-content-act-restrict</c>) and by Particle Valid (Restriction) in XSD 1.0.
/// </summary>
public class ContentSubsumptionPipelineTests
{
    private static string Types(string compositor, string baseContent, string restrictionContent) =>
        Schema(
            $"<xs:complexType name=\"b\"><xs:{compositor}>{baseContent}</xs:{compositor}></xs:complexType>"
                + "<xs:complexType name=\"r\"><xs:complexContent><xs:restriction base=\"t:b\">"
                + $"<xs:{compositor}>{restrictionContent}</xs:{compositor}>"
                + "</xs:restriction></xs:complexContent></xs:complexType>"
        );

    [Test]
    [Arguments("sequence", "<xs:any notNamespace=\"urn:x\"/>", "<xs:any notNamespace=\"urn:x urn:y\"/>")]
    [Arguments("choice", "<xs:any notNamespace=\"urn:x\"/>", "<xs:any notNamespace=\"urn:x urn:y\"/>")]
    [Arguments("sequence", "<xs:any notQName=\"t:a\"/>", "<xs:any notQName=\"t:a t:b\"/>")]
    [Arguments("choice", "<xs:any notQName=\"t:a\"/>", "<xs:any notQName=\"t:a t:b\"/>")]
    [Arguments("sequence", "<xs:any/>", "<xs:any notNamespace=\"urn:x\"/>")]
    [Arguments("sequence", "<xs:any processContents=\"skip\"/>", "<xs:element name=\"a\"/>")]
    [Arguments("choice", "<xs:element name=\"a\"/><xs:element name=\"b\"/>", "<xs:element name=\"a\"/>")]
    public async Task Version11_RestrictionThatIsSubsumed_IsValid(string compositor, string baseContent, string content)
    {
        ArgumentNullException.ThrowIfNull(compositor);
        ArgumentNullException.ThrowIfNull(baseContent);
        ArgumentNullException.ThrowIfNull(content);

        var compilation = Compile(Types(compositor, baseContent, content), XsdVersion.V11);

        await Assert.That(Describe(compilation)).IsEqualTo(string.Empty);
        await Assert.That(compilation.IsValid).IsTrue();
    }

    [Test]
    [Arguments("sequence", "<xs:any notNamespace=\"urn:x\"/>", "<xs:any notNamespace=\"urn:y\"/>")]
    [Arguments("choice", "<xs:any notNamespace=\"urn:x\"/>", "<xs:any notNamespace=\"urn:y\"/>")]
    [Arguments("sequence", "<xs:any notQName=\"t:a\"/>", "<xs:any notQName=\"t:b\"/>")]
    [Arguments("choice", "<xs:any notQName=\"t:a\"/>", "<xs:any notQName=\"t:b\"/>")]
    [Arguments("sequence", "<xs:any notNamespace=\"urn:x\"/>", "<xs:any/>")]
    [Arguments("sequence", "<xs:element name=\"a\"/>", "<xs:element name=\"c\"/>")]
    public async Task Version11_RestrictionThatIsNotSubsumed_IsReportedAtTheParticle(
        string compositor,
        string baseContent,
        string content
    )
    {
        ArgumentNullException.ThrowIfNull(compositor);
        ArgumentNullException.ThrowIfNull(baseContent);
        ArgumentNullException.ThrowIfNull(content);

        var compilation = Compile(Types(compositor, baseContent, content), XsdVersion.V11);

        await Assert.That(compilation.IsValid).IsFalse();
        await Assert.That(compilation.Result.Issues.Count).IsEqualTo(1);
        await Assert.That(compilation.Result.Issues[0].Code).IsEqualTo(XsdRuleCodes.CosContentActRestrict);
        await Assert.That(compilation.Result.Issues[0].Location.Line).IsGreaterThan(0);
    }

    [Test]
    public async Task Version10_KeepsTheParticleRestrictionRules()
    {
        var compilation = Compile(
            Types("sequence", "<xs:element name=\"a\"/>", "<xs:element name=\"c\"/>"),
            XsdVersion.V10
        );

        await Assert.That(compilation.Result.Issues.Count).IsEqualTo(1);
        await Assert.That(compilation.Result.Issues[0].Code).IsNotEqualTo(XsdRuleCodes.CosContentActRestrict);
    }

    /// <summary>
    /// The XSTS case msMeta-Particles_w3c 1.1/particlesK006 expects an error from the XSD 1.0 rule Particle Derivation OK
    /// (Elt:All - RecurseAsIfGroup). The language {epsilon, a1} of the restriction is a subset of the language of the base
    /// all group, so XSD 1.1 accepts it; the documented deviation (docs/xsd/system-xml-schema-deviations.md) rests on this.
    /// </summary>
    [Test]
    public async Task Version11_SequenceOfOptionalElementRestrictingAllGroup_IsValid()
    {
        var compilation = Compile(
            Schema(
                "<xs:complexType name=\"b\"><xs:all minOccurs=\"0\">"
                    + "<xs:element name=\"a0\" minOccurs=\"0\"/><xs:element name=\"a1\"/><xs:element name=\"a2\" minOccurs=\"0\"/>"
                    + "</xs:all></xs:complexType>"
                    + "<xs:complexType name=\"r\"><xs:complexContent><xs:restriction base=\"t:b\">"
                    + "<xs:sequence><xs:element name=\"a1\" minOccurs=\"0\" maxOccurs=\"1\"/></xs:sequence>"
                    + "</xs:restriction></xs:complexContent></xs:complexType>"
            ),
            XsdVersion.V11
        );

        await Assert.That(Describe(compilation)).IsEqualTo(string.Empty);
        await Assert.That(compilation.IsValid).IsTrue();
    }
}
