namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Registry;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron;
using NetEvolve.Schemas.Schematron.Diagnostics;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// An XSLT 4.0 element that is not implemented is rejected under <c>xslt4</c> with an error that names it, even when it has an
/// <c>xsl:fallback</c> child; <c>xslt3</c> and names that XSLT 4.0 does not define keep the forward-compatible fallback (#2881,
/// design #51 decision 3).
/// </summary>
public class UnknownElementFallbackTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static string Schema(string binding, string body) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + "<xsl:function name=\"f:run\" as=\"item()*\">"
                + body
                + "</xsl:function>"
                + "<pattern><rule context=\"doc\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
        );

    private static string WithFallback(string name) =>
        $"<xsl:{name}><xsl:fallback><xsl:sequence select=\"1\"/></xsl:fallback></xsl:{name}>";

    [Test]
    [Arguments("field")]
    [Arguments("package-location")]
    public async Task Xslt4_ElementOfXslt40WithFallback_IsRejectedWithAnErrorThatNamesIt(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var failure = Capture(() =>
            _ = SchemaValidator.ForSchematron(Schema("xslt4", WithFallback(name)).AsSpan(), SchemaSystemId).Build()
        );

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert.That(failure.Issues[0].Message).IsEqualTo($"The XSLT element 'xsl:{name}' is not supported.");
        await Assert.That(failure.Issues[0].Location.ToString()).StartsWith(SchemaSystemId);
    }

    [Test]
    [Arguments("switch")]
    [Arguments("select")]
    [Arguments("array")]
    [Arguments("array-member")]
    [Arguments("record")]
    [Arguments("item-type")]
    [Arguments("record-type")]
    [Arguments("field")]
    [Arguments("note")]
    [Arguments("package-location")]
    public async Task Xslt3_ElementOfXslt40WithFallback_TakesTheFallback(
        string name,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(name);

        cancellationToken.ThrowIfCancellationRequested();

        var validator = await SchemaValidator
            .ForSchematron(Schema("xslt3", WithFallback(name)).AsSpan(), SchemaSystemId)
            .BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    public async Task Xslt4_UnknownElementWithFallback_TakesTheFallback(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var validator = await SchemaValidator
            .ForSchematron(Schema("xslt4", WithFallback("no-such-instruction")).AsSpan(), SchemaSystemId)
            .BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    [Arguments("switch")]
    [Arguments("select")]
    [Arguments("array")]
    [Arguments("array-member")]
    [Arguments("record")]
    [Arguments("item-type")]
    [Arguments("record-type")]
    [Arguments("field")]
    [Arguments("note")]
    [Arguments("package-location")]
    public async Task Xslt3_ElementOfXslt40WithoutFallback_IsRejectedWithAnErrorThatNamesIt(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var failure = Capture(() =>
            _ = SchemaValidator.ForSchematron(Schema("xslt3", $"<xsl:{name}/>").AsSpan(), SchemaSystemId).Build()
        );

        await AssertRejected(failure, name);
    }

    [Test]
    [Arguments("item-type")]
    [Arguments("record-type")]
    [Arguments("note")]
    public async Task Xslt3_TopLevelDeclarationOfXslt40_IsRejectedWithAnErrorThatNamesIt(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var failure = Capture(() =>
            _ = SchemaValidator
                .ForSchematron(
                    Wrap(
                            $"<xsl:{name}/><pattern><rule context=\"doc\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
                            $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl}"
                        )
                        .AsSpan(),
                    SchemaSystemId
                )
                .Build()
        );

        await AssertRejected(failure, name);
    }

    private static async Task AssertRejected(SchemaCompilationException failure, string name)
    {
        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert.That(failure.Issues[0].Message).IsEqualTo($"The XSLT element 'xsl:{name}' is not supported.");
        await Assert.That(failure.Issues[0].Location.ToString()).StartsWith(SchemaSystemId);
    }
}
