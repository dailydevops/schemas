namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Registry;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron;
using NetEvolve.Schemas.Schematron.Diagnostics;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The document load options of <c>xsl:source-document</c> and <c>xsl:merge-source</c> are rejected under <c>xslt4</c> with an
/// error that names the attribute and the instruction, and are ignored as before under <c>xslt3</c> (#2903).
/// </summary>
public class LoadOptionAttributeTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static string Schema(string binding, string body) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
                + "<xsl:function name=\"f:run\" as=\"item()*\">"
                + body
                + "</xsl:function>"
                + "<pattern><rule context=\"doc\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

    private static string SourceDocument(string attributes) =>
        $"<xsl:source-document href=\"urn:synthetic:input\" {attributes}><xsl:sequence select=\".\"/></xsl:source-document>";

    private static string MergeSource(string attributes) =>
        $"<xsl:merge><xsl:merge-source select=\"(1, 2)\" {attributes}><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\".\"/></xsl:merge-action></xsl:merge>";

    private static SchemaCompilationException Fail(string binding, string body) =>
        Capture(() => _ = Builder(Schema(binding, body)).Build());

    [Test]
    [Arguments("source-document", "dtd-validation")]
    [Arguments("source-document", "retain-location")]
    [Arguments("source-document", "strip-space")]
    [Arguments("source-document", "trust-external")]
    [Arguments("source-document", "use-xsi-schema-location")]
    [Arguments("source-document", "xinclude")]
    [Arguments("merge-source", "dtd-validation")]
    [Arguments("merge-source", "retain-location")]
    [Arguments("merge-source", "strip-space")]
    [Arguments("merge-source", "trust-external")]
    public async Task Xslt4_LoadOption_IsRejectedWithAnErrorThatNamesIt(string instruction, string attribute)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(attribute);

        var attributes = $"{attribute}=\"yes\"";
        var failure = Fail(
            "xslt4",
            string.Equals(instruction, "source-document", StringComparison.Ordinal)
                ? SourceDocument(attributes)
                : MergeSource(attributes)
        );

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert
            .That(failure.Issues[0].Message)
            .IsEqualTo($"The XSLT 4.0 attribute '{attribute}' of 'xsl:{instruction}' is not supported.");
        await Assert.That(failure.Issues[0].Location.ToString()).StartsWith(SchemaSystemId);
    }

    [Test]
    [Arguments("dtd-validation=\"no\"")]
    [Arguments("retain-location=\"yes\"")]
    [Arguments("strip-space=\"yes\"")]
    [Arguments("trust-external=\"yes\"")]
    [Arguments("use-xsi-schema-location=\"yes\"")]
    [Arguments("xinclude=\"yes\"")]
    public async Task Xslt3_SourceDocumentLoadOption_StillCompiles(
        string attributes,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(attributes);

        cancellationToken.ThrowIfCancellationRequested();

        var validator = await Builder(Schema("xslt3", SourceDocument(attributes))).BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    [Arguments("dtd-validation=\"no\"")]
    [Arguments("retain-location=\"yes\"")]
    [Arguments("strip-space=\"yes\"")]
    [Arguments("trust-external=\"yes\"")]
    public async Task Xslt3_MergeSourceLoadOption_StillCompiles(string attributes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        cancellationToken.ThrowIfCancellationRequested();

        var validator = await Builder(Schema("xslt3", MergeSource(attributes))).BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    public async Task Xslt4_SourceDocumentAndMergeSourceWithoutLoadOptions_StillCompile(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var validator = await Builder(Schema("xslt4", SourceDocument(string.Empty) + MergeSource(string.Empty)))
            .BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }
}
