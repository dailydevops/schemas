namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Annotations;

using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Core;

/// <summary>The post-schema-validation properties that the annotation exposes beyond the four of XSD-16: defaulted state, defaulted value, and member type (#90).</summary>
public class AnnotationPsviTests
{
    [Test]
    public async Task MemberTypeName_OfAUnionValue_IsTheAcceptingMember()
    {
        var run = AnnotationFixture.Run("<r><u>7</u><u>true</u></r>");

        var first = run.Annotation(run.Tree.Document.FirstChild.FirstChild);
        var second = run.Annotation(run.Tree.Document.FirstChild.FirstChild.NextSibling);

        await Assert.That(first.MemberTypeName.LocalName).IsEqualTo("integer");
        await Assert.That(second.MemberTypeName.LocalName).IsEqualTo("boolean");
    }

    [Test]
    public async Task MemberTypeName_OfAnInvalidUnionValue_IsEmpty()
    {
        var run = AnnotationFixture.Run("<r><u>x</u></r>");

        await Assert.That(run.Annotation("u").MemberTypeName).IsEqualTo(default(XsdTypeName));
    }

    [Test]
    [Arguments("<r><i>1</i></r>", "i")]
    [Arguments("<r><l>1 2</l></r>", "l")]
    [Arguments("<r><c><n>1</n></c></r>", "c")]
    public async Task MemberTypeName_OfANonUnionType_IsEmpty(string xml, string element)
    {
        var run = AnnotationFixture.Run(xml);

        await Assert.That(run.Annotation(element).MemberTypeName).IsEqualTo(default(XsdTypeName));
    }

    [Test]
    public async Task Psvi_Default_HasNoMemberTypeAndIsNotDefaulted()
    {
        XsdAnnotation annotation = default;

        await Assert.That(annotation.MemberTypeName).IsEqualTo(default(XsdTypeName));
        await Assert.That(annotation.IsDefaulted).IsFalse();
        await Assert.That(annotation.DefaultedValue).IsNull();
    }

    [Test]
    [Arguments("<r/>", true, "7")]
    [Arguments("<r>3</r>", false, null)]
    public async Task IsDefaulted_OfAnElementWithADefault_FollowsTheSubstitution(
        string xml,
        bool defaulted,
        string? value
    )
    {
        var schema = new SchemaFixture();
        schema.Global(
            "r",
            SchemaFixture.Simple("integer"),
            new ElementValueConstraint(ElementValueConstraintKind.Default, "7")
        );

        var annotation = AnnotationFixture.Run(schema, xml).Annotation("r");

        await Assert.That(annotation.IsDefaulted).IsEqualTo(defaulted);
        await Assert.That(annotation.DefaultedValue).IsEqualTo(value);
    }

    [Test]
    public async Task IsDefaulted_OfAnElementWithText_IsFalse()
    {
        var run = AnnotationFixture.Run("<r><i>1</i></r>");

        await Assert.That(run.Annotation("i").IsDefaulted).IsFalse();
        await Assert.That(run.Annotation("i").DefaultedValue).IsNull();
    }
}
