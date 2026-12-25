namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.RecordTypes;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:record</c> under the <c>xslt4</c> binding (XSLT 4.0 draft, section "The xsl:record instruction", #2885): the map of the
/// <see langword="select"/> attribute or of the sequence constructor is coerced to the named labeled record type. Under <c>xslt3</c> the element
/// stays unsupported.
/// </summary>
public class RecordInstructionTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Namespaces = "xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";
    private const string Complex =
        "<xsl:record-type name=\"f:complex\" constructor=\"no\" where=\"?r ge 0e0\">"
        + "<xsl:field name=\"r\" as=\"xs:double\"/>"
        + "<xsl:field name=\"i\" as=\"xs:double\" select=\"0e0\"/>"
        + "</xsl:record-type>";

    private static string Schema(string binding, string declarations, string test) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + declarations
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} {Namespaces}"
        );

    private static string Function(string body) =>
        Complex + "<xsl:function name=\"f:make\" as=\"item()*\">" + body + "</xsl:function>";

    private static bool IsValid(string body, string test) =>
        Validate(Build(Schema("xslt4", Function(body), test)), "<doc/>").IsValid;

    private static string Messages(string declarations, string binding = "xslt4") =>
        string.Join(" | ", BuildFailure(Schema(binding, declarations, "true()")).Issues.Select(i => i.Message));

    [Test]
    public async Task Xslt4_Select_BuildsALabeledRecordWithTheDefaultOfAnOmittedField()
    {
        const string body = "<xsl:record name=\"f:complex\" select=\"map{'r': 1e0}\"/>";

        await Assert.That(IsValid(body, "f:make() instance of f:complex")).IsTrue();
        await Assert.That(IsValid(body, "f:make()?r = 1e0 and f:make()?i = 0e0")).IsTrue();
    }

    [Test]
    public async Task Xslt4_SequenceConstructor_BuildsTheRecordFromMapEntries()
    {
        const string body =
            "<xsl:record name=\"f:complex\">"
            + "<xsl:map-entry key=\"'r'\" select=\"2e0\"/><xsl:map-entry key=\"'i'\" select=\"3e0\"/></xsl:record>";

        await Assert.That(IsValid(body, "f:make() instance of f:complex and f:make()?i = 3e0")).IsTrue();
    }

    [Test]
    public async Task Xslt4_FieldValue_IsCoercedToTheFieldType()
    {
        const string body = "<xsl:record name=\"f:complex\" select=\"map{'r': 1}\"/>";

        await Assert.That(IsValid(body, "f:make()?r instance of xs:double")).IsTrue();
    }

    [Test]
    public async Task Xslt4_MissingRequiredField_IsADynamicError() =>
        await Assert
            .That(IsValid("<xsl:record name=\"f:complex\" select=\"map{'i': 1e0}\"/>", "exists(f:make())"))
            .IsFalse();

    [Test]
    public async Task Xslt4_UnknownKey_IsADynamicError() =>
        await Assert
            .That(IsValid("<xsl:record name=\"f:complex\" select=\"map{'r': 1e0, 'z': 1}\"/>", "exists(f:make())"))
            .IsFalse();

    [Test]
    public async Task Xslt4_ViolatedWhereConstraint_IsADynamicError() =>
        await Assert
            .That(IsValid("<xsl:record name=\"f:complex\" select=\"map{'r': -1e0}\"/>", "exists(f:make())"))
            .IsFalse();

    [Test]
    public async Task Xslt4_DuplicateKeys_AreAnErrorWithoutTheDuplicatesAttribute()
    {
        const string body =
            "<xsl:record name=\"f:complex\">"
            + "<xsl:map-entry key=\"'r'\" select=\"1e0\"/><xsl:map-entry key=\"'r'\" select=\"2e0\"/></xsl:record>";

        await Assert.That(IsValid(body, "exists(f:make())")).IsFalse();
    }

    [Test]
    public async Task Xslt4_DuplicatesAttribute_ResolvesSharedKeysAsForXslMap()
    {
        const string body =
            "<xsl:record name=\"f:complex\" duplicates=\"'use-last'\">"
            + "<xsl:map-entry key=\"'r'\" select=\"1e0\"/><xsl:map-entry key=\"'r'\" select=\"2e0\"/></xsl:record>";

        await Assert.That(IsValid(body, "f:make()?r = 2e0 and f:make() instance of f:complex")).IsTrue();
    }

    [Test]
    public async Task Xslt4_SelectAndSequenceConstructor_AreRejectedByTheNameOfTheInstruction()
    {
        var message = Messages(
            Function(
                "<xsl:record name=\"f:complex\" select=\"map{'r': 1e0}\"><xsl:map-entry key=\"'i'\" select=\"1e0\"/></xsl:record>"
            )
        );

        await Assert.That(message).Contains("xsl:record");
        await Assert.That(message).Contains("select attribute or a sequence constructor");
    }

    [Test]
    public async Task Xslt4_NameThatIsNoRecordType_IsAStaticError()
    {
        var message = Messages(
            Complex + "<xsl:function name=\"f:make\" as=\"item()*\"><xsl:record name=\"f:nothing\"/></xsl:function>"
        );

        await Assert.That(message).Contains("f:nothing");
    }

    [Test]
    public async Task Xslt4_MissingNameAttribute_IsAStaticError()
    {
        var message = Messages(
            Complex + "<xsl:function name=\"f:make\" as=\"item()*\"><xsl:record select=\"map{}\"/></xsl:function>"
        );

        await Assert.That(message).Contains("name");
    }

    [Test]
    public async Task Xslt4_NameThatIsNotAnEqName_IsAStaticError()
    {
        var message = Messages(
            Complex + "<xsl:function name=\"f:make\" as=\"item()*\"><xsl:record name=\"Q{urn:f\"/></xsl:function>"
        );

        await Assert.That(message).Contains("EQName");
    }

    [Test]
    public async Task Xslt4_NameOfAnItemType_IsNotARecordType()
    {
        var message = Messages(
            "<xsl:item-type name=\"f:num\" as=\"xs:integer\"/>"
                + "<xsl:function name=\"f:make\" as=\"item()*\"><xsl:record name=\"f:num\"/></xsl:function>"
        );

        await Assert.That(message).Contains("labeled record type");
    }

    [Test]
    public async Task Xslt4_OnDuplicatesWithDuplicates_IsRejectedByTheNameOfTheInstruction()
    {
        var message = Messages(
            Function(
                "<xsl:record name=\"f:complex\" duplicates=\"'use-last'\" on-duplicates=\"'x'\" select=\"map{'r': 1e0}\"/>"
            )
        );

        await Assert.That(message).Contains("xsl:record");
    }

    [Test]
    public async Task Xslt3_Record_IsRejectedWithAnErrorThatNamesIt()
    {
        var message = Messages(
            "<xsl:function name=\"f:make\" as=\"item()*\"><xsl:record name=\"f:complex\"/></xsl:function>",
            "xslt3"
        );

        await Assert.That(message).Contains("xsl:record");
    }
}
