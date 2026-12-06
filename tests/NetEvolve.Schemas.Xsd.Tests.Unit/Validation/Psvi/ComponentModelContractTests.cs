namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Psvi;

using System;
using System.Linq;
using System.Reflection;

/// <summary>Pins the shape of the public schema component model (#90, phase 1): read-only interfaces, one per component kind.</summary>
public class ComponentModelContractTests
{
    private static readonly Type[] Interfaces =
    [
        typeof(IXsdSchemaComponent),
        typeof(IXsdTypeDefinition),
        typeof(IXsdSimpleTypeDefinition),
        typeof(IXsdComplexTypeDefinition),
        typeof(IXsdElementDeclaration),
        typeof(IXsdAttributeDeclaration),
        typeof(IXsdAttributeUse),
        typeof(IXsdAttributeGroupDefinition),
        typeof(IXsdModelGroupDefinition),
        typeof(IXsdModelGroup),
        typeof(IXsdParticle),
        typeof(IXsdWildcard),
        typeof(IXsdIdentityConstraint),
        typeof(IXsdNotation),
        typeof(IXsdAssertion),
        typeof(IXsdTypeAlternative),
        typeof(IXsdTypeTable),
        typeof(IXsdFacetConstraint),
    ];

    [Test]
    public async Task Interfaces_ArePublicAndReadOnly()
    {
        foreach (var type in Interfaces)
        {
            await Assert.That(type.IsPublic && type.IsInterface).IsTrue();
            var members = type.GetMembers(BindingFlags.Public | BindingFlags.Instance);
            await Assert.That(members.OfType<MethodInfo>().Where(m => !m.IsSpecialName)).IsEmpty();
            await Assert.That(members.OfType<PropertyInfo>().Where(p => p.CanWrite)).IsEmpty();
        }
    }

    [Test]
    public async Task Components_DeriveFromTheCommonComponent()
    {
        foreach (
            var type in Interfaces.Where(t => t != typeof(IXsdSchemaComponent) && t != typeof(IXsdFacetConstraint))
        )
        {
            await Assert.That(typeof(IXsdSchemaComponent).IsAssignableFrom(type)).IsTrue();
        }
    }

    [Test]
    public async Task ComponentKind_CoversTheInternalKindsByName()
    {
        var internalKinds = Enum.GetNames<Contracts.XsdComponentKind>();

        await Assert.That(Enum.GetNames<XsdSchemaComponentKind>()).IsEquivalentTo(internalKinds);
    }

    [Test]
    public async Task ValueConstraint_DefaultIsNone()
    {
        var constraint = default(XsdValueConstraint);

        await Assert.That(constraint.Kind).IsEqualTo(XsdValueConstraintKind.None);
        await Assert.That(constraint.Value).IsNull();
    }

    [Test]
    public async Task ValueConstraint_KeepsKindAndValue()
    {
        var constraint = new XsdValueConstraint(XsdValueConstraintKind.Fixed, "7");

        await Assert.That(constraint.Kind).IsEqualTo(XsdValueConstraintKind.Fixed);
        await Assert.That(constraint.Value).IsEqualTo("7");
        await Assert.That(constraint).IsEqualTo(new XsdValueConstraint(XsdValueConstraintKind.Fixed, "7"));
    }

    [Test]
    public async Task ValueConstraint_NoneDropsTheValue()
    {
        var constraint = new XsdValueConstraint(XsdValueConstraintKind.None, "ignored");

        await Assert.That(constraint.Value).IsNull();
        await Assert.That(constraint == default).IsTrue();
    }

    [Test]
    public async Task ValueConstraint_EqualityComparesKindAndValue()
    {
        var a = new XsdValueConstraint(XsdValueConstraintKind.Fixed, "7");
        var same = new XsdValueConstraint(XsdValueConstraintKind.Fixed, "7");
        var otherKind = new XsdValueConstraint(XsdValueConstraintKind.Default, "7");
        var otherValue = new XsdValueConstraint(XsdValueConstraintKind.Fixed, "8");

        await Assert.That(a == same).IsTrue();
        await Assert.That(a != otherKind).IsTrue();
        await Assert.That(a != otherValue).IsTrue();
        await Assert.That(a.Equals((object)same)).IsTrue();
        await Assert.That(a.Equals((object)"7")).IsFalse();
        await Assert.That(a.GetHashCode()).IsEqualTo(same.GetHashCode());
    }

    [Test]
    public async Task ValueConstraint_WithoutKindNoneRejectsNullValue() =>
        await Assert
            .That(() => new XsdValueConstraint(XsdValueConstraintKind.Default, null!))
            .Throws<ArgumentNullException>();

    [Test]
    public async Task DerivationKinds_AreFlagsAlignedWithTheInternalMethods()
    {
        await Assert.That(typeof(XsdDerivationKinds).IsDefined(typeof(FlagsAttribute), false)).IsTrue();
        foreach (var name in Enum.GetNames<Contracts.XsdDerivationMethod>())
        {
            await Assert
                .That((int)Enum.Parse<XsdDerivationKinds>(name))
                .IsEqualTo((int)Enum.Parse<Contracts.XsdDerivationMethod>(name));
        }
    }
}
