namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Psvi;

using System;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Validation.Annotations;
using NetEvolve.Schemas.Xsd.Validation.Core;

/// <summary>The opt-in activation of the PSVI properties and their population by the streaming validator (#90 phase 2).</summary>
public class PsviActivationTests
{
    [Test]
    public async Task Builder_Default_IsBasic()
    {
        var builder = SchemaValidator.ForXsd();

        await Assert.That(builder.PsviLevel).IsEqualTo(XsdPsviLevel.Basic);
        await Assert.That(builder.WithPsviLevel(XsdPsviLevel.Full).PsviLevel).IsEqualTo(XsdPsviLevel.Full);
    }

    [Test]
    [Arguments(-1)]
    [Arguments(2)]
    public async Task WithPsviLevel_OutOfRange_Throws(int level)
    {
        var builder = SchemaValidator.ForXsd();

        _ = await Assert.That(() => builder.WithPsviLevel((XsdPsviLevel)level)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Basic_Annotations_HaveNoPsviProperties()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Basic);

        var element = PsviFixture.Element(result, "u");
        var attribute = PsviFixture.Attribute(result, "root", "a");

        await Assert.That(element.Declaration).IsNull();
        await Assert.That(element.MemberType).IsNull();
        await Assert.That(element.SchemaDefault).IsNull();
        await Assert.That(attribute.Declaration).IsNull();
        await Assert.That(attribute.SchemaDefault).IsNull();
        await Assert.That(element.Validity).IsEqualTo(XsdValidity.Valid);
        await Assert.That(element.TypeName.LocalName).IsEqualTo("num");
        await Assert.That(element.MemberTypeName.LocalName).IsEqualTo("integer");
    }

    [Test]
    public async Task Basic_ListenerInterest_StaysUnchanged_AndNoDeclarationStoreExists()
    {
        var table = new AnnotationTable();
        var listener = new AnnotationListener(table);

        await Assert
            .That(listener.Interest)
            .IsEqualTo(ListenerInterest.Attribute | ListenerInterest.SimpleValue | ListenerInterest.EndElement);
        await Assert.That(table.HasDeclarations).IsFalse();
    }

    [Test]
    public async Task Full_AllocatesMoreThanBasic_BecauseOnlyFullStoresDeclarations()
    {
        _ = PsviFixture.Run(XsdPsviLevel.Basic);
        _ = PsviFixture.Run(XsdPsviLevel.Full);

        var basic = Measure(XsdPsviLevel.Basic);
        var full = Measure(XsdPsviLevel.Full);

        await Assert.That(full).IsGreaterThan(basic);
    }

    private static long Measure(XsdPsviLevel level)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        _ = PsviFixture.Run(level);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Test]
    public async Task Full_Element_HasItsDeclaration()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full);

        var declaration = PsviFixture.Element(result, "root").Declaration as IXsdElementDeclaration;
        var inner = PsviFixture.Element(result, "u").Declaration as IXsdElementDeclaration;

        await Assert.That(declaration).IsNotNull();
        await Assert.That(declaration!.Name.LocalName).IsEqualTo("root");
        await Assert.That(declaration.Kind).IsEqualTo(XsdSchemaComponentKind.ElementDeclaration);
        await Assert.That(declaration.IsGlobal).IsTrue();
        await Assert.That(declaration.TypeDefinition).IsAssignableTo<IXsdComplexTypeDefinition>();
        await Assert.That(inner!.Name.LocalName).IsEqualTo("u");
        await Assert.That(inner.IsGlobal).IsFalse();
        await Assert.That(inner.TypeDefinition.Name.LocalName).IsEqualTo("num");
    }

    [Test]
    public async Task Full_Attribute_HasItsDeclaration()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full);

        var declaration = PsviFixture.Attribute(result, "root", "a").Declaration as IXsdAttributeDeclaration;

        await Assert.That(declaration).IsNotNull();
        await Assert.That(declaration!.Name.LocalName).IsEqualTo("a");
        await Assert.That(declaration.TypeDefinition.Name.LocalName).IsEqualTo("int");
        await Assert
            .That(declaration.ValueConstraint)
            .IsEqualTo(new XsdValueConstraint(XsdValueConstraintKind.Default, "7"));
    }

    [Test]
    public async Task Full_DefaultedAttribute_HasDeclarationAndSchemaDefault()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full, "<root c=\"z\"><u>1</u></root>");

        // The tree of the input has no node for a defaulted attribute; the copy of the run has.
        var owner = result.Document.Document.FirstChild;
        var found = false;
        for (var a = owner.FirstAttribute; !a.IsEmpty; a = a.NextAttribute)
        {
            if (
                string.Equals(result.Document.Names.GetString(a.Name.Local), "a", StringComparison.Ordinal)
                && result.TryGetAnnotation(a, out var annotation)
            )
            {
                found = true;
                await Assert.That(annotation.IsDefaulted).IsTrue();
                await Assert.That(annotation.SchemaDefault).IsEqualTo("7");
                await Assert.That(annotation.Declaration).IsNotNull();
            }
        }

        await Assert.That(found).IsTrue();
    }

    [Test]
    [Arguments("d", "dv")]
    [Arguments("f", "5")]
    [Arguments("p", null)]
    [Arguments("u", null)]
    public async Task Full_SchemaDefault_OfAnElement_IsTheValueConstraintOfItsDeclaration(
        string local,
        string? expected
    )
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full);

        await Assert.That(PsviFixture.Element(result, local).SchemaDefault).IsEqualTo(expected);
    }

    [Test]
    [Arguments("a", "7")]
    [Arguments("b", "x")]
    [Arguments("c", null)]
    public async Task Full_SchemaDefault_OfAnAttribute_IsTheValueConstraintOfItsDeclaration(
        string local,
        string? expected
    )
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full, "<root a=\"1\" b=\"x\" c=\"z\"><u>1</u></root>");

        await Assert.That(PsviFixture.Attribute(result, "root", local).SchemaDefault).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<root><u>7</u></root>", "integer")]
    [Arguments("<root><u>true</u></root>", "boolean")]
    public async Task Full_MemberType_OfAUnionValue_IsTheAcceptingMember(string xml, string expected)
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full, xml);

        var member = PsviFixture.Element(result, "u").MemberType;

        await Assert.That(member).IsNotNull();
        await Assert.That(member!.Name.LocalName).IsEqualTo(expected);
        await Assert.That(member.Kind).IsEqualTo(XsdSchemaComponentKind.SimpleType);
        await Assert.That(member.Variety).IsEqualTo(XsdSimpleTypeVariety.Atomic);
    }

    [Test]
    public async Task Full_MemberType_OfANonUnionOrInvalidValue_IsNull()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full, "<root><u>x</u><p>t</p></root>");

        await Assert.That(PsviFixture.Element(result, "u").MemberType).IsNull();
        await Assert.That(PsviFixture.Element(result, "p").MemberType).IsNull();
    }

    [Test]
    public async Task Default_Annotation_HasNoPsviProperties()
    {
        XsdAnnotation annotation = default;

        await Assert.That(annotation.Declaration).IsNull();
        await Assert.That(annotation.MemberType).IsNull();
        await Assert.That(annotation.SchemaDefault).IsNull();
    }

    [Test]
    public async Task Full_Views_KeepTheirIdentity()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full, "<root><u>1</u></root>");

        var first = PsviFixture.Element(result, "root").Declaration;
        var second = PsviFixture.Element(result, "root").Declaration;

        await Assert.That(first).IsSameReferenceAs(second);
    }
}
