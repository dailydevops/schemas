namespace NetEvolve.Schemas.Xml.Tests.Unit.Model.Loading;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Dtd.Validation.Pipeline;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>The opt-in xml:id support of the reader (DEF-67, #79).</summary>
public class XmlIdTests
{
    private static readonly XmlReaderOptions On = XmlReaderOptions.Default.WithXmlId(true);

    private static XmlParseException Fail(string xml, XmlReaderOptions options)
    {
        try
        {
            _ = XmlDocumentLoader.Load(xml.AsSpan(), options);
        }
        catch (XmlParseException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("The document loaded.");
    }

    [Test]
    public async Task OptionIsOffByDefault() => await Assert.That(XmlReaderOptions.Default.XmlId).IsFalse();

    [Test]
    public async Task WithXmlId_DoesNotChangeTheSource()
    {
        var copy = XmlReaderOptions.Default.WithXmlId(true);

        await Assert.That(copy.XmlId).IsTrue();
        await Assert.That(XmlReaderOptions.Default.XmlId).IsFalse();
    }

    [Test]
    public async Task On_AssignsTheIdTypeAndNormalizesTheValue()
    {
        var tree = XmlDocumentLoader.Load("<r><a xml:id=\"  x1  \"/></r>".AsSpan(), On);
        var attribute = tree.Document.FirstChild.FirstChild.FirstAttribute;

        await Assert.That(attribute.AttributeType).IsEqualTo(DtdAttributeType.Id);
        await Assert.That(attribute.StringValue).IsEqualTo("x1");
    }

    [Test]
    public async Task Off_KeepsTheAttributeUntyped()
    {
        var tree = XmlDocumentLoader.Load("<r><a xml:id=\"  x1  \"/></r>".AsSpan());
        var attribute = tree.Document.FirstChild.FirstChild.FirstAttribute;

        await Assert.That(attribute.AttributeType).IsNull();
        await Assert.That(attribute.StringValue).IsEqualTo("  x1  ");
    }

    [Test]
    public async Task Off_DuplicateAndNonNcNameValuesLoad()
    {
        var tree = XmlDocumentLoader.Load("<r><a xml:id=\"1\"/><b xml:id=\"1\"/></r>".AsSpan());

        await Assert.That(tree.Document.FirstChild.FirstChild.FirstAttribute.StringValue).IsEqualTo("1");
    }

    [Test]
    [Arguments("<r xml:id=\"1a\"/>")]
    [Arguments("<r xml:id=\"a:b\"/>")]
    [Arguments("<r xml:id=\"\"/>")]
    [Arguments("<r xml:id=\"a b\"/>")]
    public async Task On_ValueThatIsNoNcName_ReportsXml8001(string xml)
    {
        ArgumentNullException.ThrowIfNull(xml);

        await Assert.That(Fail(xml, On).Diagnostic!.Code).IsEqualTo(XmlErrorCodes.XML8001);
    }

    [Test]
    public async Task On_DuplicateValue_ReportsXml8002AtTheSecondOccurrence()
    {
        var diagnostic = Fail("<r><a xml:id=\"x\"/><b xml:id=\" x \"/></r>", On).Diagnostic!;

        await Assert.That(diagnostic.Code).IsEqualTo(XmlErrorCodes.XML8002);
        await Assert.That(diagnostic.Position.Line).IsEqualTo(1);
        await Assert.That(diagnostic.Position.Column).IsGreaterThan(20);
    }

    [Test]
    public async Task On_DtdDeclaredId_IsLeftToTheDtdChecks()
    {
        // The DTD declares xml:id as ID: the reader does not report the duplicate, so the DTD ID checks report it once.
        const string xml =
            "<!DOCTYPE r [<!ELEMENT r (a*)><!ELEMENT a EMPTY><!ATTLIST a xml:id ID #IMPLIED>]><r><a xml:id=\"x\"/><a xml:id=\"x\"/></r>";

        var tree = XmlDocumentLoader.Load(xml.AsSpan(), On.WithDtdProcessing(true));

        await Assert
            .That(tree.Document.FirstChild.FirstChild.FirstAttribute.AttributeType)
            .IsEqualTo(DtdAttributeType.Id);

        // The DTD ID check runs once and reports the duplicate once; the reader adds no XML8002.
        var result = DtdValidatingPipeline.Validate(xml.AsSpan(), readerOptions: On.WithDtdProcessing(true));

        await Assert.That(result.IsWellFormed).IsTrue();
        await Assert.That(result.Issues.Issues.Count(i => i.Severity == IssueSeverity.Error)).IsEqualTo(1);
        await Assert.That(result.Issues.Issues.Count(i => i.Code == DtdValidityCodes.XML5009.Code)).IsEqualTo(1);
    }

    [Test]
    [Arguments(
        "<!DOCTYPE r [<!ELEMENT r (a*)><!ELEMENT a EMPTY><!ATTLIST a k ID #IMPLIED>]><r><a k=\"x\"/><a xml:id=\"x\"/></r>"
    )]
    [Arguments(
        "<!DOCTYPE r [<!ELEMENT r ANY><!ELEMENT a EMPTY><!ELEMENT b EMPTY><!ATTLIST a xml:id ID #IMPLIED>]><r><a xml:id=\"x\"/><b xml:id=\"x\"/></r>"
    )]
    public async Task On_XmlIdClashingWithDtdDeclaredId_ReportsXml5009Once(string xml)
    {
        ArgumentNullException.ThrowIfNull(xml);

        // The shared ID space: the DTD ID check sees the Id type of the undeclared xml:id and reports the clash; the reader adds no XML8002.
        var result = DtdValidatingPipeline.Validate(xml.AsSpan(), readerOptions: On.WithDtdProcessing(true));

        await Assert.That(result.IsWellFormed).IsTrue();
        await Assert.That(result.Issues.Issues.Count(i => i.Code == DtdValidityCodes.XML5009.Code)).IsEqualTo(1);
    }

    [Test]
    [Arguments("CDATA")]
    [Arguments("NMTOKEN")]
    public async Task On_DtdDeclaredNonIdType_IsOverriddenToId(string type)
    {
        ArgumentNullException.ThrowIfNull(type);

        var tree = XmlDocumentLoader.Load(
            ("<!DOCTYPE r [<!ELEMENT r ANY><!ATTLIST r xml:id " + type + " #IMPLIED>]><r xml:id=\" q \"/>").AsSpan(),
            On.WithDtdProcessing(true)
        );
        var attribute = tree.Document.FirstChild.FirstAttribute;

        await Assert.That(attribute.AttributeType).IsEqualTo(DtdAttributeType.Id);
        await Assert.That(attribute.StringValue).IsEqualTo("q");
    }

    [Test]
    public async Task On_WithDtdProcessing_TypesAnUndeclaredXmlId()
    {
        var tree = XmlDocumentLoader.Load(
            "<!DOCTYPE r [<!ELEMENT r ANY>]><r xml:id=\"q\"/>".AsSpan(),
            On.WithDtdProcessing(true)
        );

        await Assert.That(tree.Document.FirstChild.FirstAttribute.AttributeType).IsEqualTo(DtdAttributeType.Id);
    }
}
