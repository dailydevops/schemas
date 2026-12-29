namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Merge;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The compile of <c>xsl:merge</c>: the binding, the structure, and the attributes that are not supported.</summary>
public class MergeCompileTests
{
    private const string Xslt = "http://www.w3.org/1999/XSL/Transform";
    private const string Source =
        "<xsl:merge-source select=\"(1, 2)\"><xsl:merge-key select=\".\"/></xsl:merge-source>";
    private const string Action = "<xsl:merge-action><xsl:sequence select=\".\"/></xsl:merge-action>";

    private static DiagnosticCode Compile(string merge, string binding = "xslt3")
    {
        var schema = Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
                + "<xsl:function name=\"f:m\" as=\"item()*\">"
                + merge
                + "</xsl:function><pattern id=\"p\"><rule context=\"doc\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:f=\"urn:f\""
        );

        return BuildFailure(schema).Issues[0].Code;
    }

    private static string Merge(string content) => $"<xsl:merge>{content}</xsl:merge>";

    [Test]
    public async Task Merge_WithTheXslt2Binding_IsTheUnsupportedConstructError() =>
        await Assert
            .That(Compile(Merge(Source + Action), "xslt2"))
            .IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);

    [Test]
    [Arguments("use-accumulators=\"a\"")]
    [Arguments("validation=\"strict\"")]
    public async Task MergeSource_WithAnUnsupportedAttribute_IsTheUnsupportedConstructError(string attribute)
    {
        ArgumentNullException.ThrowIfNull(attribute);
        var source =
            $"<xsl:merge-source select=\"(1, 2)\" {attribute}><xsl:merge-key select=\".\"/></xsl:merge-source>";

        await Assert.That(Compile(Merge(source + Action))).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }

    [Test]
    public async Task MergeSource_WithType_IsTheUnsupportedConstructError()
    {
        var source =
            "<xsl:merge-source for-each-source=\"'a.xml'\" select=\"(1, 2)\" type=\"xs:string\"><xsl:merge-key select=\".\"/></xsl:merge-source>";

        await Assert.That(Compile(Merge(source + Action))).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }

    [Test]
    [Arguments("preserve")]
    [Arguments("strip")]
    public async Task MergeSource_WithValidationWithoutForEachSource_IsAttributeInvalid(string validation)
    {
        ArgumentNullException.ThrowIfNull(validation);
        var source =
            $"<xsl:merge-source select=\"(1, 2)\" validation=\"{validation}\"><xsl:merge-key select=\".\"/></xsl:merge-source>";

        await Assert.That(Compile(Merge(source + Action))).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    [Arguments("data-type=\"decimal\"")]
    [Arguments("collation=\"urn:other\"")]
    [Arguments("lang=\"en\"")]
    public async Task MergeKey_WithAnUnsupportedAttribute_IsTheUnsupportedConstructError(string attribute)
    {
        ArgumentNullException.ThrowIfNull(attribute);
        var source =
            $"<xsl:merge-source select=\"(1, 2)\"><xsl:merge-key select=\".\" {attribute}/></xsl:merge-source>";

        await Assert.That(Compile(Merge(source + Action))).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }

    [Test]
    public async Task MergeSource_WithForEachItemAndForEachSource_IsAttributeInvalid()
    {
        var source =
            "<xsl:merge-source select=\"(1, 2)\" for-each-item=\"(1)\" for-each-source=\"'a.xml'\"><xsl:merge-key select=\".\"/></xsl:merge-source>";

        await Assert.That(Compile(Merge(source + Action))).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task MergeSource_WithAnInvalidStreamableValue_IsAttributeInvalid()
    {
        var source =
            "<xsl:merge-source select=\"(1, 2)\" streamable=\"maybe\"><xsl:merge-key select=\".\"/></xsl:merge-source>";

        await Assert.That(Compile(Merge(source + Action))).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task MergeKey_WithContentInsteadOfSelect_IsTheUnsupportedConstructError()
    {
        var source =
            "<xsl:merge-source select=\"(1, 2)\"><xsl:merge-key><xsl:sequence select=\".\"/></xsl:merge-key></xsl:merge-source>";

        await Assert.That(Compile(Merge(source + Action))).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }

    [Test]
    public async Task MergeKey_WithoutSelect_IsTheMissingAttributeError()
    {
        var source = "<xsl:merge-source select=\"(1, 2)\"><xsl:merge-key/></xsl:merge-source>";

        await Assert.That(Compile(Merge(source + Action))).IsEqualTo(SchematronDiagnosticCodes.AttributeMissing);
    }

    [Test]
    public async Task MergeSource_WithoutSelect_IsTheMissingAttributeError()
    {
        var source = "<xsl:merge-source><xsl:merge-key select=\".\"/></xsl:merge-source>";

        await Assert.That(Compile(Merge(source + Action))).IsEqualTo(SchematronDiagnosticCodes.AttributeMissing);
    }

    [Test]
    public async Task MergeSource_WithoutKey_IsMisplaced()
    {
        var source = "<xsl:merge-source select=\"(1, 2)\"/>";

        await Assert.That(Compile(Merge(source + Action))).IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);
    }

    [Test]
    public async Task Merge_WithoutSource_IsMisplaced() =>
        await Assert.That(Compile(Merge(Action))).IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);

    [Test]
    public async Task Merge_WithoutAction_IsMisplaced() =>
        await Assert.That(Compile(Merge(Source))).IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);

    [Test]
    public async Task Merge_SourceAfterTheAction_IsMisplaced() =>
        await Assert
            .That(Compile(Merge(Source + Action + Source)))
            .IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);

    [Test]
    public async Task Merge_SourcesWithAnotherNumberOfKeys_AreInvalid()
    {
        var two =
            "<xsl:merge-source select=\"(1, 2)\"><xsl:merge-key select=\".\"/><xsl:merge-key select=\".\"/></xsl:merge-source>";

        await Assert.That(Compile(Merge(Source + two + Action))).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task Merge_SourcesWithAnotherOrder_AreInvalid()
    {
        var down =
            "<xsl:merge-source select=\"(1, 2)\"><xsl:merge-key select=\".\" order=\"descending\"/></xsl:merge-source>";

        await Assert.That(Compile(Merge(Source + down + Action))).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task Merge_TwoSourcesWithOneName_AreInvalid()
    {
        var named = "<xsl:merge-source name=\"x\" select=\"(1, 2)\"><xsl:merge-key select=\".\"/></xsl:merge-source>";

        await Assert.That(Compile(Merge(named + named + Action))).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task MergeAction_OutsideAMerge_IsMisplaced() =>
        await Assert.That(Compile(Action)).IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);

    [Test]
    public async Task MergeSource_OutsideAMerge_IsMisplaced() =>
        await Assert.That(Compile(Source)).IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);

    [Test]
    public async Task MergeKey_OutsideAMerge_IsMisplaced() =>
        await Assert
            .That(Compile("<xsl:merge-key select=\".\"/>"))
            .IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);

    [Test]
    public async Task Merge_WithTextContent_IsMisplaced() =>
        await Assert
            .That(Compile(Merge($"text{Source}{Action}")))
            .IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);

    [Test]
    public async Task Merge_WithAnotherElement_IsMisplaced() =>
        await Assert
            .That(Compile(Merge($"{Source}<xsl:sequence select=\".\"/>{Action}")))
            .IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);

    [Test]
    public async Task Merge_WithTwoActions_IsMisplaced() =>
        await Assert
            .That(Compile(Merge(Source + Action + Action)))
            .IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);

    [Test]
    public async Task MergeSource_WithTextContent_IsMisplaced() =>
        await Assert
            .That(
                Compile(
                    Merge(
                        $"<xsl:merge-source select=\"(1, 2)\">text<xsl:merge-key select=\".\"/></xsl:merge-source>{Action}"
                    )
                )
            )
            .IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);

    [Test]
    public async Task MergeSource_WithAnotherElement_IsMisplaced() =>
        await Assert
            .That(
                Compile(
                    Merge(
                        "<xsl:merge-source select=\"(1, 2)\"><xsl:sequence select=\".\"/><xsl:merge-key select=\".\"/></xsl:merge-source>"
                            + Action
                    )
                )
            )
            .IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);

    [Test]
    public async Task MergeSource_WithAFailingUseWhen_IsInvalid() =>
        await Assert
            .That(
                Compile(
                    Merge(
                        "<xsl:merge-source use-when=\"1 idiv 0\" select=\"(1, 2)\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
                            + Source
                            + Action
                    )
                )
            )
            .IsNotEqualTo(SchematronDiagnosticCodes.ElementMisplaced);

    [Test]
    public async Task Registry_HoldsTheMergeInstructionAndItsThreeChildren()
    {
        var registry = XsltRegistryCatalog.Shared.Default;

        await Assert.That(registry.TryGet(new XPathQName(Xslt, "merge"), out var merge)).IsTrue();
        await Assert.That(merge.Position).IsEqualTo(XsltPosition.Instruction);
        foreach (var child in new[] { "merge-source", "merge-key", "merge-action" })
        {
            await Assert.That(registry.TryGet(new XPathQName(Xslt, child), out var found)).IsTrue();
            await Assert.That(found.Position).IsEqualTo(XsltPosition.Child);
        }
    }
}
