namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Psvi;

using System;
using System.Linq;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Tree;

/// <summary>The compiled components implement the public views, one test per component kind (#90 phase 2).</summary>
public class ComponentViewTests
{
    private const string Ns = "urn:t";

    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:t="urn:t" targetNamespace="urn:t" elementFormDefault="qualified">
          <xs:notation name="gif" public="image/gif" system="viewer.exe"/>
          <xs:simpleType name="code">
            <xs:restriction base="xs:string"><xs:maxLength value="3"/></xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="codes"><xs:list itemType="t:code"/></xs:simpleType>
          <xs:simpleType name="either"><xs:union memberTypes="xs:integer t:code"/></xs:simpleType>
          <xs:attributeGroup name="ag">
            <xs:attribute name="x" type="xs:int" use="required"/>
            <xs:anyAttribute namespace="##other" processContents="lax"/>
          </xs:attributeGroup>
          <xs:group name="mg">
            <xs:choice>
              <xs:element name="c1" type="xs:string"/>
              <xs:element name="c2" type="xs:int"/>
            </xs:choice>
          </xs:group>
          <xs:complexType name="ct" abstract="true">
            <xs:sequence>
              <xs:group ref="t:mg"/>
              <xs:any namespace="##other" processContents="skip" minOccurs="0" maxOccurs="unbounded"/>
            </xs:sequence>
            <xs:attributeGroup ref="t:ag"/>
            <xs:assert test="@x gt 0"/>
          </xs:complexType>
          <xs:complexType name="sc">
            <xs:simpleContent><xs:extension base="xs:int"/></xs:simpleContent>
          </xs:complexType>
          <xs:element name="root" type="t:ct" nillable="true">
            <xs:key name="k"><xs:selector xpath="t:c1"/><xs:field xpath="."/></xs:key>
            <xs:keyref name="kr" refer="t:k"><xs:selector xpath="t:c2"/><xs:field xpath="."/></xs:keyref>
          </xs:element>
          <xs:element name="alt" type="xs:integer">
            <xs:alternative test="@v" type="xs:int"/>
            <xs:alternative type="xs:integer"/>
          </xs:element>
          <xs:element name="head" type="xs:string" abstract="true"/>
          <xs:element name="member" substitutionGroup="t:head"/>
          <xs:element name="scel" type="t:sc"/>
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
    public async Task SimpleType_Atomic_ExposesVarietyBaseFinalAndFacets()
    {
        var type = Get<IXsdSimpleTypeDefinition>(XsdComponentKind.SimpleType, "code");

        await Assert.That(type.Kind).IsEqualTo(XsdSchemaComponentKind.SimpleType);
        await Assert.That(type.Name).IsEqualTo(new XPathQName(Ns, "code"));
        await Assert.That(type.IsAnonymous).IsFalse();
        await Assert.That(type.Variety).IsEqualTo(XsdSimpleTypeVariety.Atomic);
        await Assert.That(type.BaseType!.Name.LocalName).IsEqualTo("string");
        await Assert.That(type.ItemType).IsNull();
        await Assert.That(type.MemberTypes).IsEmpty();
        await Assert.That(type.Final).IsEqualTo(XsdDerivationKinds.None);
        await Assert.That(type.Facets.Any(f => f.Name == "maxLength")).IsTrue();
    }

    [Test]
    public async Task SimpleType_List_ExposesItemType()
    {
        var type = Get<IXsdSimpleTypeDefinition>(XsdComponentKind.SimpleType, "codes");

        await Assert.That(type.Variety).IsEqualTo(XsdSimpleTypeVariety.List);
        await Assert.That(type.ItemType!.Name.LocalName).IsEqualTo("code");
    }

    [Test]
    public async Task SimpleType_Union_ExposesMemberTypes()
    {
        var type = Get<IXsdSimpleTypeDefinition>(XsdComponentKind.SimpleType, "either");

        await Assert.That(type.Variety).IsEqualTo(XsdSimpleTypeVariety.Union);
        await Assert.That(type.MemberTypes.Select(m => m.Name.LocalName)).IsEquivalentTo(["integer", "code"]);
    }

    [Test]
    public async Task SimpleType_BuiltIn_IsAView()
    {
        var type = NetEvolve
            .Schemas.Xsd.Components.XsdBuiltInTypes.For(NetEvolve.Schemas.Xml.Datatypes.Contracts.XsdVersion.V11)
            .OfType<IXsdSimpleTypeDefinition>()
            .Single(t => t.Name.LocalName == "string");

        await Assert.That(type.Name).IsEqualTo(new XPathQName("http://www.w3.org/2001/XMLSchema", "string"));
        await Assert.That(type.Variety).IsEqualTo(XsdSimpleTypeVariety.Atomic);
        await Assert.That(type.IsAnonymous).IsFalse();
        await Assert.That(type.BaseType!.Name.LocalName).IsEqualTo("anySimpleType");
        await Assert.That(type.MemberTypes).IsEmpty();
    }

    [Test]
    public async Task ComplexType_ExposesContentAttributesAndAssertions()
    {
        var type = Get<IXsdComplexTypeDefinition>(XsdComponentKind.ComplexType, "ct");

        await Assert.That(type.Kind).IsEqualTo(XsdSchemaComponentKind.ComplexType);
        await Assert.That(type.IsAbstract).IsTrue();
        await Assert.That(type.ContentKind).IsEqualTo(XsdContentKind.ElementOnly);
        await Assert.That(type.DerivationMethod).IsEqualTo(XsdDerivationKinds.Restriction);
        await Assert.That(type.BaseType!.Name.LocalName).IsEqualTo("anyType");
        await Assert.That(type.SimpleContentType).IsNull();
        await Assert.That(type.ContentParticle).IsNotNull();
        await Assert.That(type.AttributeUses.Select(u => u.Name.LocalName)).IsEquivalentTo(["x"]);
        await Assert.That(type.AttributeWildcard).IsNotNull();
        await Assert.That(type.Assertions.Count).IsEqualTo(1);
        await Assert.That(type.Assertions[0].Test).IsEqualTo("@x gt 0");
        await Assert.That(type.Assertions[0].Kind).IsEqualTo(XsdSchemaComponentKind.Assertion);
    }

    [Test]
    public async Task ComplexType_SimpleContent_ExposesTheSimpleContentType()
    {
        var type = Get<IXsdComplexTypeDefinition>(XsdComponentKind.ComplexType, "sc");

        await Assert.That(type.ContentKind).IsEqualTo(XsdContentKind.Simple);
        await Assert.That(type.DerivationMethod).IsEqualTo(XsdDerivationKinds.Extension);
        await Assert.That(type.SimpleContentType!.Name.LocalName).IsEqualTo("int");
        await Assert.That(type.ContentParticle).IsNull();
        await Assert.That(type.Assertions).IsEmpty();
    }

    [Test]
    public async Task ElementDeclaration_ExposesTypeFlagsConstraintsAndSubstitutionGroup()
    {
        var root = Get<IXsdElementDeclaration>(XsdComponentKind.ElementDeclaration, "root");
        var member = Get<IXsdElementDeclaration>(XsdComponentKind.ElementDeclaration, "member");
        var head = Get<IXsdElementDeclaration>(XsdComponentKind.ElementDeclaration, "head");

        await Assert.That(root.IsGlobal).IsTrue();
        await Assert.That(root.IsNillable).IsTrue();
        await Assert.That(root.IsAbstract).IsFalse();
        await Assert.That(root.TypeDefinition.Name.LocalName).IsEqualTo("ct");
        await Assert.That(root.ValueConstraint.Kind).IsEqualTo(XsdValueConstraintKind.None);
        await Assert.That(root.TypeTable).IsNull();
        await Assert.That(head.IsAbstract).IsTrue();
        await Assert.That(member.SubstitutionGroupAffiliations.Single()).IsSameReferenceAs(head);
        await Assert.That(member.TypeDefinition.Name.LocalName).IsEqualTo("string");
    }

    [Test]
    public async Task AttributeDeclaration_AndUse_ExposeTheirProperties()
    {
        var type = Get<IXsdComplexTypeDefinition>(XsdComponentKind.ComplexType, "ct");

        var use = type.AttributeUses.Single();

        await Assert.That(use.Kind).IsEqualTo(XsdSchemaComponentKind.AttributeUse);
        await Assert.That(use.IsRequired).IsTrue();
        await Assert.That(use.AttributeDeclaration.Kind).IsEqualTo(XsdSchemaComponentKind.AttributeDeclaration);
        await Assert.That(use.AttributeDeclaration.TypeDefinition.Name.LocalName).IsEqualTo("int");
        await Assert.That(use.AttributeDeclaration.IsInheritable).IsFalse();
        await Assert.That(use.ValueConstraint.Kind).IsEqualTo(XsdValueConstraintKind.None);
    }

    [Test]
    public async Task AttributeGroup_ExposesUsesAndWildcard()
    {
        var group = Get<IXsdAttributeGroupDefinition>(XsdComponentKind.AttributeGroup, "ag");

        await Assert.That(group.Kind).IsEqualTo(XsdSchemaComponentKind.AttributeGroup);
        await Assert.That(group.AttributeUses.Single().AttributeDeclaration.Name.LocalName).IsEqualTo("x");
        await Assert.That(group.AttributeWildcard!.ProcessContents).IsEqualTo(XsdWildcardProcessing.Lax);
    }

    [Test]
    public async Task ModelGroupDefinition_ModelGroup_AndParticle_ExposeTheContentModel()
    {
        var definition = Get<IXsdModelGroupDefinition>(XsdComponentKind.ModelGroupDefinition, "mg");

        await Assert.That(definition.Kind).IsEqualTo(XsdSchemaComponentKind.ModelGroupDefinition);
        await Assert.That(definition.ModelGroup.Kind).IsEqualTo(XsdSchemaComponentKind.ModelGroup);
        await Assert.That(definition.ModelGroup.Compositor).IsEqualTo(XsdCompositor.Choice);

        var particle = definition.ModelGroup.Particles[0];
        await Assert.That(particle.Kind).IsEqualTo(XsdSchemaComponentKind.Particle);
        await Assert.That(particle.MinOccurs).IsEqualTo(1);
        await Assert.That(particle.MaxOccurs).IsEqualTo(1);
        await Assert.That(particle.Term).IsAssignableTo<IXsdElementDeclaration>();
    }

    [Test]
    public async Task Particle_Unbounded_HasNoMaxOccurs_AndAWildcardTerm()
    {
        var type = Get<IXsdComplexTypeDefinition>(XsdComponentKind.ComplexType, "ct");

        var sequence = (IXsdModelGroup)type.ContentParticle!.Term;
        var wildcard = sequence.Particles.Single(p => p.Term is IXsdWildcard);

        await Assert.That(sequence.Compositor).IsEqualTo(XsdCompositor.Sequence);
        await Assert.That(wildcard.MinOccurs).IsEqualTo(0);
        await Assert.That(wildcard.MaxOccurs).IsNull();
        var term = (IXsdWildcard)wildcard.Term;
        await Assert.That(term.Kind).IsEqualTo(XsdSchemaComponentKind.Wildcard);
        await Assert.That(term.ProcessContents).IsEqualTo(XsdWildcardProcessing.Skip);
        await Assert.That(term.NamespaceConstraint).IsEqualTo(XsdNamespaceConstraintVariety.Not);
        await Assert.That(term.Namespaces).IsEquivalentTo([Ns]);
    }

    [Test]
    public async Task IdentityConstraints_ExposeCategorySelectorFieldsAndReference()
    {
        var root = Get<IXsdElementDeclaration>(XsdComponentKind.ElementDeclaration, "root");

        var key = root.IdentityConstraints.Single(c => c.Category == XsdIdentityConstraintCategory.Key);
        var keyRef = root.IdentityConstraints.Single(c => c.Category == XsdIdentityConstraintCategory.KeyRef);

        await Assert.That(key.Kind).IsEqualTo(XsdSchemaComponentKind.IdentityConstraint);
        await Assert.That(key.Name).IsEqualTo(new XPathQName(Ns, "k"));
        await Assert.That(key.Selector).IsEqualTo("t:c1");
        await Assert.That(key.Fields).IsEquivalentTo(["."]);
        await Assert.That(key.ReferencedKey).IsNull();
        await Assert.That(keyRef.ReferencedKey).IsSameReferenceAs(key);
    }

    [Test]
    public async Task Notation_ExposesIdentifiers()
    {
        var notation = Get<IXsdNotation>(XsdComponentKind.Notation, "gif");

        await Assert.That(notation.Kind).IsEqualTo(XsdSchemaComponentKind.Notation);
        await Assert.That(notation.PublicIdentifier).IsEqualTo("image/gif");
        await Assert.That(notation.SystemIdentifier).IsEqualTo("viewer.exe");
    }

    [Test]
    public async Task TypeTable_AndAlternatives_AreExposed()
    {
        var alt = Get<IXsdElementDeclaration>(XsdComponentKind.ElementDeclaration, "alt");

        var table = alt.TypeTable;

        await Assert.That(table).IsNotNull();
        await Assert.That(table!.Kind).IsEqualTo(XsdSchemaComponentKind.TypeTable);
        await Assert.That(table.Alternatives.Count).IsEqualTo(1);
        await Assert.That(table.Alternatives[0].Kind).IsEqualTo(XsdSchemaComponentKind.TypeAlternative);
        await Assert.That(table.Alternatives[0].Test).IsEqualTo("@v");
        await Assert.That(table.Alternatives[0].TypeDefinition.Name.LocalName).IsEqualTo("int");
        await Assert.That(table.DefaultTypeDefinition.Test).IsNull();
        await Assert.That(table.DefaultTypeDefinition.TypeDefinition.Name.LocalName).IsEqualTo("integer");
    }

    [Test]
    public async Task Views_KeepTheirIdentity_AcrossReads()
    {
        var type = Get<IXsdComplexTypeDefinition>(XsdComponentKind.ComplexType, "ct");

        await Assert.That(type.ContentParticle).IsSameReferenceAs(type.ContentParticle);
        await Assert.That(type.AttributeUses[0]).IsSameReferenceAs(type.AttributeUses[0]);
    }
}
