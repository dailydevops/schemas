namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Psvi;

using System.Linq;
using NetEvolve.Schemas.Xsd.Validation.Annotations;
using NetEvolve.Schemas.Xsd.Validation.Tree;

/// <summary>The validation context, the schema error codes, and the schema information of the annotation (#90 phase 3).</summary>
public class PsviSchemaInformationTests
{
    private const string LaxSchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="known" type="xs:int"/>
          <xs:element name="root">
            <xs:complexType>
              <xs:sequence>
                <xs:any processContents="lax"/>
              </xs:sequence>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    [Test]
    public async Task Basic_Annotation_HasNoContextCodesOrInformation()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Basic, "<root a=\"x\" c=\"z\"><u>7</u></root>");

        var element = PsviFixture.Element(result, "root");

        await Assert.That(element.SchemaErrorCodes).IsEmpty();
        await Assert.That(element.ValidationContext.IsEmpty).IsTrue();
        await Assert.That(element.SchemaInformation).IsEmpty();
    }

    [Test]
    public async Task Default_Annotation_HasNoContextCodesOrInformation()
    {
        var annotation = default(XsdAnnotation);

        await Assert.That(annotation.SchemaErrorCodes).IsEmpty();
        await Assert.That(annotation.ValidationContext.IsEmpty).IsTrue();
        await Assert.That(annotation.SchemaInformation).IsEmpty();
    }

    [Test]
    public async Task Full_ValidElement_HasNoSchemaErrorCodes()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full);

        await Assert.That(PsviFixture.Element(result, "u").SchemaErrorCodes).IsEmpty();
        await Assert.That(PsviFixture.Element(result, "root").SchemaErrorCodes).IsEmpty();
        await Assert.That(PsviFixture.Attribute(result, "root", "a").SchemaErrorCodes).IsEmpty();
    }

    [Test]
    public async Task Full_InvalidSimpleValue_RecordsTheCodeOnThatElementOnly()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full, "<root a=\"3\" c=\"z\"><u>7</u><f>6</f></root>");

        var f = PsviFixture.Element(result, "f");

        await Assert.That(f.Validity).IsEqualTo(XsdValidity.Invalid);
        await Assert.That(f.SchemaErrorCodes).Count().IsEqualTo(1);
        await Assert.That(f.SchemaErrorCodes[0]).IsEqualTo("cvc-elt");
        await Assert.That(PsviFixture.Element(result, "root").SchemaErrorCodes).IsEmpty();
    }

    [Test]
    public async Task Full_InvalidParent_RecordsTheCodeOfItsOwnConstraintNotOfTheChild()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full, "<root a=\"3\" c=\"z\"><u>7</u><x/></root>");

        var root = PsviFixture.Element(result, "root");

        await Assert.That(root.Validity).IsEqualTo(XsdValidity.Invalid);
        await Assert.That(root.SchemaErrorCodes).Contains("cvc-complex-type");
    }

    [Test]
    public async Task Full_MissingRequiredAttribute_RecordsComplexTypeOnTheElement()
    {
        var schema = PsviFixture.Schema.Replace(
            "name=\"c\" type=\"xs:string\"",
            "name=\"c\" type=\"xs:string\" use=\"required\"",
            StringComparison.Ordinal
        );

        var result = PsviFixture.Run(XsdPsviLevel.Full, "<root a=\"3\"><u>7</u></root>", schema);

        await Assert.That(PsviFixture.Element(result, "root").SchemaErrorCodes).Contains("cvc-complex-type");
        await Assert.That(PsviFixture.Attribute(result, "root", "a").SchemaErrorCodes).IsEmpty();
    }

    [Test]
    public async Task Full_InvalidAttribute_RecordsTheCodeOnTheAttribute()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full, "<root a=\"3\" b=\"y\" c=\"z\"><u>7</u></root>");

        var attribute = PsviFixture.Attribute(result, "root", "b");

        await Assert.That(attribute.Validity).IsEqualTo(XsdValidity.Invalid);
        await Assert.That(attribute.SchemaErrorCodes).Count().IsEqualTo(1);
        await Assert.That(attribute.SchemaErrorCodes[0]).IsEqualTo("cvc-au");
        await Assert.That(PsviFixture.Attribute(result, "root", "c").SchemaErrorCodes).IsEmpty();
        await Assert.That(PsviFixture.Element(result, "root").SchemaErrorCodes).IsEmpty();
    }

    [Test]
    public async Task Full_AttributeNotAllowed_RecordsTheCodeOnTheElementBecauseTheAttributeHasNoAnnotation()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full, "<root z=\"1\" a=\"3\" c=\"z\"><u>7</u></root>");

        await Assert.That(PsviFixture.Element(result, "root").SchemaErrorCodes).Contains("cvc-complex-type");
        await Assert.That(PsviFixture.Attribute(result, "root", "a").SchemaErrorCodes).IsEmpty();
        await Assert.That(PsviFixture.Attribute(result, "root", "c").SchemaErrorCodes).IsEmpty();
    }

    [Test]
    public async Task Full_ValidationContext_OfNestedElementsAndAttributes_IsTheAssessmentRoot()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full);

        var root = PsviFixture.Node(result, "root");

        await Assert.That(PsviFixture.Element(result, "root").ValidationContext == root).IsTrue();
        await Assert.That(PsviFixture.Element(result, "u").ValidationContext == root).IsTrue();
        await Assert.That(PsviFixture.Element(result, "p").ValidationContext == root).IsTrue();
        await Assert.That(PsviFixture.Attribute(result, "root", "a").ValidationContext == root).IsTrue();
    }

    [Test]
    public async Task Full_ValidationContext_BelowAnUnassessedElement_IsTheElementThatStartedAssessment()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full, "<root><unknown><known>1</known></unknown></root>", LaxSchema);

        var known = PsviFixture.Node(result, "known");

        await Assert.That(PsviFixture.Element(result, "known").ValidationContext == known).IsTrue();
        await Assert
            .That(PsviFixture.Element(result, "root").ValidationContext == PsviFixture.Node(result, "root"))
            .IsTrue();
    }

    [Test]
    public async Task Full_SchemaInformation_ListsTheNamespaceAndTheSchemaDocument()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full);

        var information = PsviFixture.Element(result, "u").SchemaInformation;

        await Assert.That(information).Count().IsEqualTo(1);
        await Assert.That(information[0].TargetNamespace).IsEmpty();
        await Assert.That(information[0].SchemaDocuments.Single()).IsEqualTo("file:///s.xsd");
        await Assert.That(PsviFixture.Attribute(result, "root", "a").SchemaInformation).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Full_SchemaInformation_GroupsDocumentsByTargetNamespace()
    {
        const string schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns="urn:t" targetNamespace="urn:t" elementFormDefault="qualified">
              <xs:element name="root" type="xs:string"/>
            </xs:schema>
            """;

        var result = PsviFixture.Run(XsdPsviLevel.Full, "<root xmlns=\"urn:t\">x</root>", schema);

        var information = PsviFixture.Element(result, "root").SchemaInformation;

        await Assert
            .That(information.Single(i => i.TargetNamespace == "urn:t").SchemaDocuments)
            .Contains("file:///s.xsd");
    }

    [Test]
    public async Task Table_Basic_KeepsNoDetails()
    {
        var table = new AnnotationTable();
        var record = new AnnotationRecord(1, -1, null, XsdValidity.Valid, false);

        table.Element(in record);
        table.ElementDetails(1, 1, ["cvc-elt"]);
        table.AttributeDetails(1, ["cvc-au"]);

        await Assert.That(table.DetailOf(in record).ContextOrdinal).IsEqualTo(0);
        await Assert.That(table.DetailOf(in record).ErrorCodes).IsNull();
    }

    [Test]
    public async Task Table_Full_KeepsDetailsPerNode_AndForgetsThemOnClear()
    {
        var table = new AnnotationTable(true);
        var element = new AnnotationRecord(40, -1, null, XsdValidity.Invalid, false);
        var attribute = new AnnotationRecord(40, 0, null, XsdValidity.Invalid, false);

        table.Element(in element);
        table.ElementDetails(40, 7, ["cvc-elt"]);
        table.Attribute(in attribute);
        table.AttributeDetails(9, ["cvc-au"]);

        await Assert.That(table.DetailOf(in element).ContextOrdinal).IsEqualTo(7);
        await Assert.That(table.DetailOf(in element).ErrorCodes![0]).IsEqualTo("cvc-elt");
        await Assert.That(table.DetailOf(in attribute).ContextOrdinal).IsEqualTo(9);
        await Assert.That(table.DetailOf(in attribute).ErrorCodes![0]).IsEqualTo("cvc-au");

        table.Clear();

        await Assert.That(table.DetailOf(in element).ErrorCodes).IsNull();
        await Assert.That(table.DetailOf(in attribute).ErrorCodes).IsNull();
        await Assert
            .That(table.DetailOf(new AnnotationRecord(500, -1, null, XsdValidity.Valid, false)).ContextOrdinal)
            .IsEqualTo(0);
    }

    [Test]
    public async Task Table_ElementDetails_WithOrdinalBelowOne_Throws()
    {
        var table = new AnnotationTable(true);

        _ = await Assert.That(() => table.ElementDetails(0, 1, null)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Table_AttributeDetails_WithoutRecord_IsIgnored()
    {
        var table = new AnnotationTable(true);

        table.AttributeDetails(1, ["cvc-au"]);

        await Assert.That(table.AttributeCount).IsEqualTo(0);
    }

    [Test]
    public async Task TreeDefaults_ForwardsTheDetailsToTheStoringSink()
    {
        var table = new AnnotationTable(true);
        var defaults = new TreeDefaults(table);
        var element = new AnnotationRecord(1, -1, null, XsdValidity.Invalid, false);

        defaults.Element(in element);
        defaults.ElementDetails(1, 1, ["cvc-type"]);
        defaults.Attribute(new AnnotationRecord(1, 0, null, XsdValidity.Invalid, false));
        defaults.AttributeDetails(1, ["cvc-au"]);

        await Assert.That(table.DetailOf(in element).ErrorCodes![0]).IsEqualTo("cvc-type");
        await Assert
            .That(table.DetailOf(new AnnotationRecord(1, 0, null, XsdValidity.Invalid, false)).ErrorCodes![0])
            .IsEqualTo("cvc-au");
    }

    [Test]
    public async Task TreeDefaults_WithASinkWithoutDetails_IgnoresThem()
    {
        var defaults = new TreeDefaults(new PlainSink());

        defaults.ElementDetails(1, 1, ["cvc-type"]);
        defaults.AttributeDetails(1, ["cvc-au"]);

        await Assert.That(defaults.TakeValue()).IsNull();
    }

    [Test]
    public async Task Full_ErrorCodes_AreDistinctPerNode()
    {
        var result = PsviFixture.Run(XsdPsviLevel.Full, "<root a=\"3\" c=\"z\"><u>7</u><x/><y/></root>");

        var codes = PsviFixture.Element(result, "root").SchemaErrorCodes;

        await Assert.That(codes.Count(code => code == "cvc-complex-type")).IsEqualTo(1);
    }

    private sealed class PlainSink : IAnnotationSink
    {
        public void Element(in AnnotationRecord record) { }

        public void Attribute(in AnnotationRecord record) { }
    }
}
