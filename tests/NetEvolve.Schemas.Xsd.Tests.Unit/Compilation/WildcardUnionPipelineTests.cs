namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>
/// The attribute wildcard of an extension is the union of the own wildcard and the one of the base type. XSD 1.0 cannot express every union
/// (<c>cos-aw-union</c>); XSD 1.1 defines the union of every pair (Structures 3.10.6.3).
/// </summary>
public class WildcardUnionPipelineTests
{
    private const string Other = "<xs:anyAttribute namespace=\"##other\" processContents=\"lax\"/>";
    private const string Set = "<xs:anyAttribute namespace=\"##local urn:b\" processContents=\"lax\"/>";

    private static string ComplexContent(string baseWildcard, string ownWildcard) =>
        Schema(
            $"<xs:complexType name=\"b\"><xs:sequence/>{baseWildcard}</xs:complexType>"
                + $"<xs:complexType name=\"d\"><xs:complexContent><xs:extension base=\"t:b\"><xs:sequence/>{ownWildcard}</xs:extension></xs:complexContent></xs:complexType>"
        );

    private static string SimpleContent(string baseWildcard, string ownWildcard) =>
        Schema(
            $"<xs:complexType name=\"b\"><xs:simpleContent><xs:extension base=\"xs:string\">{baseWildcard}</xs:extension></xs:simpleContent></xs:complexType>"
                + $"<xs:complexType name=\"d\"><xs:simpleContent><xs:extension base=\"t:b\">{ownWildcard}</xs:extension></xs:simpleContent></xs:complexType>"
        );

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Version10_UnionThatIsNotExpressible_IsReported(bool simple)
    {
        var schema = simple ? SimpleContent(Other, Set) : ComplexContent(Other, Set);

        await Assert.That(Codes(Compile(schema, XsdVersion.V10))).Contains(XsdRuleCodes.CosAwUnion);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Version11_UnionOfANegationAndASetThatHoldsNoneOfItsNamespacesButTheAbsentOne_IsTheNegationWithoutTheSet(
        bool simple
    )
    {
        var schema = simple ? SimpleContent(Other, Set) : ComplexContent(Other, Set);

        var compilation = Compile(schema, XsdVersion.V11);

        await Assert.That(Describe(compilation)).IsEqualTo(string.Empty);
        var wildcard = Get<ComplexTypeDefinition>(compilation, XsdComponentKind.ComplexType, "d").AttributeWildcard!;
        await Assert.That(wildcard.Allows(new XPathQName("urn:b", "x"))).IsTrue();
        await Assert.That(wildcard.Allows(new XPathQName(string.Empty, "x"))).IsTrue();
        await Assert.That(wildcard.Allows(new XPathQName("urn:z", "x"))).IsTrue();
        await Assert.That(wildcard.Allows(new XPathQName(Tns, "x"))).IsFalse();
    }

    [Test]
    public async Task Version11_UnionWithADisallowedName_KeepsTheNamesThatBothOperandsDisallow()
    {
        const string BaseWildcard = "<xs:anyAttribute notQName=\"t:a t:b\" processContents=\"lax\"/>";
        const string OwnWildcard = "<xs:anyAttribute namespace=\"##local\" processContents=\"lax\"/>";

        var compilation = Compile(ComplexContent(BaseWildcard, OwnWildcard), XsdVersion.V11);

        await Assert.That(Describe(compilation)).IsEqualTo(string.Empty);
        var wildcard = Get<ComplexTypeDefinition>(compilation, XsdComponentKind.ComplexType, "d").AttributeWildcard!;
        await Assert.That(wildcard.Allows(new XPathQName(Tns, "a"))).IsFalse();
        await Assert.That(wildcard.Allows(new XPathQName(Tns, "c"))).IsTrue();
        await Assert.That(wildcard.Allows(new XPathQName(string.Empty, "a"))).IsTrue();
    }
}
