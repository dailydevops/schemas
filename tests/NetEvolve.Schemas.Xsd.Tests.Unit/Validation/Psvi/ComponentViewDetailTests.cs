namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Psvi;

using System;
using System.Linq;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Tree;
using NetEvolve.Schemas.Xsd.Validation.Annotations;
using XsdVersion = NetEvolve.Schemas.Xml.Datatypes.Contracts.XsdVersion;

/// <summary>The details of the component views: value constraints, flags, wildcard varieties, facets, occurrences, and inherited assertions (#90 phase 2).</summary>
public class ComponentViewDetailTests
{
    private const string Ns = "urn:t";

    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:t="urn:t" targetNamespace="urn:t" elementFormDefault="qualified">
          <xs:simpleType name="facets">
            <xs:restriction base="xs:string">
              <xs:minLength value="1"/>
              <xs:pattern value="[a-z]+"/>
              <xs:enumeration value="a"/>
              <xs:whiteSpace value="collapse"/>
            </xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="digits">
            <xs:restriction base="xs:decimal"><xs:totalDigits value="5"/><xs:maxInclusive value="9"/></xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="tokens"><xs:restriction base="xs:NMTOKENS"><xs:minLength value="1"/></xs:restriction></xs:simpleType>
          <xs:complexType name="base">
            <xs:attribute name="x" type="xs:int"/>
            <xs:assert test="@x gt 0"/>
          </xs:complexType>
          <xs:complexType name="derived">
            <xs:complexContent><xs:extension base="t:base"/></xs:complexContent>
          </xs:complexType>
          <xs:complexType name="all" final="extension" block="restriction">
            <xs:all>
              <xs:element name="a" type="xs:string" minOccurs="0"/>
              <xs:element name="b" type="xs:string" default="dv"/>
            </xs:all>
            <xs:attribute name="d" type="xs:int" default="3"/>
            <xs:attribute name="i" type="xs:int" inheritable="true"/>
            <xs:anyAttribute namespace="urn:a urn:b" processContents="strict"/>
          </xs:complexType>
          <xs:complexType name="open">
            <xs:sequence>
              <xs:any namespace="##any" processContents="lax"/>
              <xs:any notNamespace="urn:n" notQName="t:x" processContents="skip" minOccurs="2" maxOccurs="7"/>
              <xs:any namespace="urn:n" minOccurs="0" maxOccurs="5000000000"/>
            </xs:sequence>
          </xs:complexType>
          <xs:element name="fixed" type="xs:int" fixed="5" block="extension" final="restriction"/>
          <xs:element name="plain"/>
          <xs:element name="alt" type="xs:integer">
            <xs:alternative test="@v" type="xs:int"/>
          </xs:element>
        </xs:schema>
        """;

    private static readonly NetEvolve.Schemas.Xsd.Validation.Assembly.ValidationCore Core = TreeFixture.Core(Schema);

    private static T Get<T>(XsdComponentKind kind, string local)
        where T : class
    {
        _ = Core.Schema.TryGet(kind, new XPathQName(Ns, local), out var component);
        return component as T ?? throw new InvalidOperationException($"{local} does not implement {typeof(T).Name}.");
    }

    [Test]
    public async Task Facets_AreNamedLikeTheSchemaDocument()
    {
        var facets = Get<IXsdSimpleTypeDefinition>(XsdComponentKind.SimpleType, "facets").Facets;
        var digits = Get<IXsdSimpleTypeDefinition>(XsdComponentKind.SimpleType, "digits").Facets;

        await Assert.That(facets.Select(f => f.Name)).Contains("minLength");
        await Assert.That(facets.Select(f => f.Name)).Contains("pattern");
        await Assert.That(facets.Select(f => f.Name)).Contains("enumeration");
        await Assert.That(facets.Select(f => f.Name)).Contains("whiteSpace");
        await Assert.That(digits.Select(f => f.Name)).Contains("totalDigits");
        await Assert.That(digits.Select(f => f.Name)).Contains("maxInclusive");
        await Assert.That(facets.All(f => f.Value.Length == 0 && !f.IsFixed)).IsTrue();
    }

    [Test]
    public async Task Facets_AreCachedPerType()
    {
        var type = Get<IXsdSimpleTypeDefinition>(XsdComponentKind.SimpleType, "facets");

        await Assert.That(type.Facets).IsSameReferenceAs(type.Facets);
    }

    [Test]
    public async Task BuiltInListType_IsAListWithFacetsAndNoItemType()
    {
        var type = NetEvolve
            .Schemas.Xsd.Components.XsdBuiltInTypes.For(XsdVersion.V11)
            .OfType<IXsdSimpleTypeDefinition>()
            .Single(t => t.Name.LocalName == "NMTOKENS");

        await Assert.That(type.Variety).IsEqualTo(XsdSimpleTypeVariety.List);
        await Assert.That(type.ItemType).IsNull();
        await Assert.That(type.Final).IsEqualTo(XsdDerivationKinds.None);
        await Assert.That(type.Kind).IsEqualTo(XsdSchemaComponentKind.SimpleType);
        await Assert.That(type.Facets).IsSameReferenceAs(type.Facets);
        await Assert.That(type.Facets).IsNotEmpty();
    }

    [Test]
    public async Task BuiltInAnySimpleType_HasNoFacets_AndAComplexBase()
    {
        var type = NetEvolve
            .Schemas.Xsd.Components.XsdBuiltInTypes.For(XsdVersion.V11)
            .OfType<IXsdSimpleTypeDefinition>()
            .Single(t => t.Name.LocalName == "anySimpleType");

        await Assert.That(type.BaseType).IsAssignableTo<IXsdComplexTypeDefinition>();
        await Assert.That(type.Facets).IsEmpty();
    }

    [Test]
    public async Task ComplexType_Derived_InheritsTheAssertionsOfItsBase()
    {
        var derived = Get<IXsdComplexTypeDefinition>(XsdComponentKind.ComplexType, "derived");

        await Assert.That(derived.DerivationMethod).IsEqualTo(XsdDerivationKinds.Extension);
        await Assert.That(derived.Assertions.Select(a => a.Test)).IsEquivalentTo(["@x gt 0"]);
    }

    [Test]
    public async Task ComplexType_AnyType_HasNoAssertions()
    {
        var any =
            Get<IXsdComplexTypeDefinition>(XsdComponentKind.ComplexType, "all").BaseType as IXsdComplexTypeDefinition;

        await Assert.That(any).IsNotNull();
        await Assert.That(any!.Assertions).IsEmpty();
    }

    [Test]
    public async Task ComplexType_ExposesFinalBlockAndAllGroup()
    {
        var type = Get<IXsdComplexTypeDefinition>(XsdComponentKind.ComplexType, "all");

        var group = (IXsdModelGroup)type.ContentParticle!.Term;

        await Assert.That(type.Final).IsEqualTo(XsdDerivationKinds.Extension);
        await Assert.That(type.Block).IsEqualTo(XsdDerivationKinds.Restriction);
        await Assert.That(group.Compositor).IsEqualTo(XsdCompositor.All);
        await Assert.That(group.Particles.Count).IsEqualTo(2);
        await Assert.That(group.Particles[0].MinOccurs).IsEqualTo(0);
        await Assert
            .That(((IXsdElementDeclaration)group.Particles[1].Term).ValueConstraint)
            .IsEqualTo(new XsdValueConstraint(XsdValueConstraintKind.Default, "dv"));
    }

    [Test]
    public async Task AttributeUses_ExposeDefaultsInheritabilityAndAnEnumeratedWildcard()
    {
        var type = Get<IXsdComplexTypeDefinition>(XsdComponentKind.ComplexType, "all");

        var d = type.AttributeUses.Single(u => u.Name.LocalName == "d");
        var i = type.AttributeUses.Single(u => u.Name.LocalName == "i");
        var wildcard = type.AttributeWildcard!;

        await Assert.That(d.IsRequired).IsFalse();
        await Assert.That(d.ValueConstraint).IsEqualTo(new XsdValueConstraint(XsdValueConstraintKind.Default, "3"));
        await Assert.That(i.IsInheritable).IsTrue();
        await Assert.That(wildcard.ProcessContents).IsEqualTo(XsdWildcardProcessing.Strict);
        await Assert.That(wildcard.NamespaceConstraint).IsEqualTo(XsdNamespaceConstraintVariety.Enumeration);
        await Assert.That(wildcard.Namespaces).IsEquivalentTo(["urn:a", "urn:b"]);
        await Assert.That(wildcard.DisallowedNames).IsEmpty();
    }

    [Test]
    public async Task Wildcards_ExposeAnyNegatedAndEnumeratedConstraints()
    {
        var type = Get<IXsdComplexTypeDefinition>(XsdComponentKind.ComplexType, "open");

        var particles = ((IXsdModelGroup)type.ContentParticle!.Term).Particles;
        var any = (IXsdWildcard)particles[0].Term;
        var negated = (IXsdWildcard)particles[1].Term;
        var local = (IXsdWildcard)particles[2].Term;

        await Assert.That(any.NamespaceConstraint).IsEqualTo(XsdNamespaceConstraintVariety.Any);
        await Assert.That(any.Namespaces).IsEmpty();
        await Assert.That(any.ProcessContents).IsEqualTo(XsdWildcardProcessing.Lax);
        await Assert.That(negated.NamespaceConstraint).IsEqualTo(XsdNamespaceConstraintVariety.Not);
        await Assert.That(negated.Namespaces).IsEquivalentTo(["urn:n"]);
        await Assert.That(negated.DisallowedNames).IsEquivalentTo([new XPathQName(Ns, "x")]);
        await Assert.That(negated.ProcessContents).IsEqualTo(XsdWildcardProcessing.Skip);
        await Assert.That(negated.Kind).IsEqualTo(XsdSchemaComponentKind.Wildcard);
        await Assert.That(local.NamespaceConstraint).IsEqualTo(XsdNamespaceConstraintVariety.Enumeration);
        await Assert.That(local.Namespaces).IsEquivalentTo(["urn:n"]);
    }

    [Test]
    public async Task Particle_ReportsOccurrences_AndClampsAHugeMaximum()
    {
        var type = Get<IXsdComplexTypeDefinition>(XsdComponentKind.ComplexType, "open");

        var particles = ((IXsdModelGroup)type.ContentParticle!.Term).Particles;

        await Assert.That(particles[1].MinOccurs).IsEqualTo(2);
        await Assert.That(particles[1].MaxOccurs).IsEqualTo(7);
        await Assert.That(particles[2].MaxOccurs).IsEqualTo(int.MaxValue);
    }

    [Test]
    public async Task ElementDeclaration_Fixed_ExposesConstraintAndDerivationControls()
    {
        var element = Get<IXsdElementDeclaration>(XsdComponentKind.ElementDeclaration, "fixed");

        await Assert.That(element.ValueConstraint).IsEqualTo(new XsdValueConstraint(XsdValueConstraintKind.Fixed, "5"));
        await Assert.That(element.Block).IsEqualTo(XsdDerivationKinds.Extension);
        await Assert.That(element.Final).IsEqualTo(XsdDerivationKinds.Restriction);
        await Assert.That(element.SubstitutionGroupAffiliations).IsEmpty();
        await Assert.That(element.IdentityConstraints).IsEmpty();
    }

    [Test]
    public async Task ElementDeclaration_WithoutAType_IsAnyType()
    {
        var element = Get<IXsdElementDeclaration>(XsdComponentKind.ElementDeclaration, "plain");

        await Assert.That(element.TypeDefinition.Name.LocalName).IsEqualTo("anyType");
    }

    [Test]
    public async Task TypeTable_WithoutADefaultAlternative_ReportsAnyTypeAsTheDefault()
    {
        var table = Get<IXsdElementDeclaration>(XsdComponentKind.ElementDeclaration, "alt").TypeTable!;

        await Assert.That(table.Name).IsEqualTo(default(XPathQName));
        await Assert.That(table.Location).IsNotEqualTo(default(DocumentLocation));
        await Assert.That(table.DefaultTypeDefinition.Kind).IsEqualTo(XsdSchemaComponentKind.TypeAlternative);
        await Assert.That(table.DefaultTypeDefinition.Name).IsEqualTo(default(XPathQName));
        await Assert.That(table.DefaultTypeDefinition.Location).IsEqualTo(default(DocumentLocation));
        await Assert.That(table.DefaultTypeDefinition.Test).IsNull();
        await Assert.That(table.DefaultTypeDefinition.TypeDefinition.Name.LocalName).IsEqualTo("anyType");
        await Assert.That(table.DefaultTypeDefinition).IsSameReferenceAs(table.DefaultTypeDefinition);
    }

    [Test]
    public async Task Required_OfAnAbsentComponent_Throws()
    {
        _ = await Assert.That(() => PsviMap.Required<string>(null)).Throws<InvalidOperationException>();
        await Assert.That(PsviMap.Required("x")).IsEqualTo("x");
    }

    [Test]
    public async Task Processing_MapsEveryValue()
    {
        await Assert.That(PsviMap.Processing(XsdProcessContents.Strict)).IsEqualTo(XsdWildcardProcessing.Strict);
        await Assert.That(PsviMap.Processing(XsdProcessContents.Lax)).IsEqualTo(XsdWildcardProcessing.Lax);
        await Assert.That(PsviMap.Processing(XsdProcessContents.Skip)).IsEqualTo(XsdWildcardProcessing.Skip);
    }

    [Test]
    public async Task AnnotationTable_KeepsDeclarationsAcrossGrowth_AndForgetsThemOnClear()
    {
        var table = new AnnotationTable(true);
        var element = Get<IXsdComponent>(XsdComponentKind.ElementDeclaration, "plain");
        var attribute = Get<IXsdComponent>(XsdComponentKind.ElementDeclaration, "fixed");

        for (var ordinal = 1; ordinal <= 40; ordinal++)
        {
            table.ElementDeclaration(ordinal, element);
            table.Element(new AnnotationRecord(ordinal, -1, null, XsdValidity.Valid, false));
            for (var index = 0; index < 2; index++)
            {
                table.Attribute(new AnnotationRecord(ordinal, index, null, XsdValidity.Valid, false));
                table.AttributeDeclaration(attribute);
            }
        }

        _ = table.TryGetElement(40, out var last);
        _ = table.TryGetAttribute(40, 1, out var lastAttribute);

        await Assert.That(table.DeclarationOf(in last)).IsSameReferenceAs(element);
        await Assert.That(table.DeclarationOf(in lastAttribute)).IsSameReferenceAs(attribute);

        table.Clear();
        _ = table.TryGetElement(40, out var gone);

        await Assert.That(table.DeclarationOf(in last)).IsNull();
        await Assert.That(gone.Ordinal).IsEqualTo(0);
    }

    [Test]
    public async Task AnnotationTable_WithoutDeclarationStore_IgnoresDeclarations()
    {
        var table = new AnnotationTable();
        var element = Get<IXsdComponent>(XsdComponentKind.ElementDeclaration, "plain");
        var record = new AnnotationRecord(1, -1, null, XsdValidity.Valid, false);

        table.ElementDeclaration(1, element);
        table.AttributeDeclaration(element);
        table.Element(record);

        await Assert.That(table.HasDeclarations).IsFalse();
        await Assert.That(table.DeclarationOf(in record)).IsNull();
    }

    [Test]
    public async Task AnnotationTable_AttributeDeclarationWithoutARecord_IsIgnored_AndAnOrdinalBelowOneThrows()
    {
        var table = new AnnotationTable(true);
        var element = Get<IXsdComponent>(XsdComponentKind.ElementDeclaration, "plain");

        table.AttributeDeclaration(element);
        var record = new AnnotationRecord(1, 0, null, XsdValidity.Valid, false);

        await Assert.That(table.DeclarationOf(in record)).IsNull();
        _ = await Assert.That(() => table.ElementDeclaration(0, element)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task AnnotationListener_AtFullLevel_WithASinkThatKeepsNoDeclarations_StaysQuiet()
    {
        var listener = new AnnotationListener(new PlainSink(), true);

        await Assert
            .That(listener.Interest)
            .IsEqualTo(ListenerInterest.Attribute | ListenerInterest.SimpleValue | ListenerInterest.EndElement);
    }

    private sealed class PlainSink : IAnnotationSink
    {
        public void Element(in AnnotationRecord record) { }

        public void Attribute(in AnnotationRecord record) { }
    }
}
