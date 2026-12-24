namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Registry;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron;
using NetEvolve.Schemas.Schematron.Diagnostics;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// XSLT 4.0 attributes that no instruction reads yet are rejected under <c>xslt4</c> with an error that names the instruction
/// and the attribute, and are ignored as before under <c>xslt3</c> (#2880, design #51 decision 3).
/// </summary>
public class UnreadAttributeTests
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

    [Test]
    [Arguments("when", "select", "<xsl:choose><xsl:when test=\"true()\" select=\"1\"/></xsl:choose>")]
    [Arguments(
        "otherwise",
        "select",
        "<xsl:choose><xsl:when test=\"false()\"/><xsl:otherwise select=\"1\"/></xsl:choose>"
    )]
    [Arguments("text", "select", "<xsl:text select=\"'a'\"/>")]
    [Arguments("text", "cdata", "<xsl:text cdata=\"yes\">a</xsl:text>")]
    [Arguments("value-of", "cdata", "<xsl:value-of select=\"'a'\" cdata=\"yes\"/>")]
    [Arguments(
        "for-each-group",
        "split-when",
        "<xsl:for-each-group select=\"(1, 2)\" split-when=\"true()\"><xsl:sequence select=\".\"/></xsl:for-each-group>"
    )]
    [Arguments(
        "for-each-group",
        "merge-when",
        "<xsl:for-each-group select=\"(1, 2)\" group-by=\".\" merge-when=\"true()\"><xsl:sequence select=\".\"/></xsl:for-each-group>"
    )]
    [Arguments(
        "analyze-string",
        "compiled-regex",
        "<xsl:analyze-string select=\"'a'\" regex=\"a\" compiled-regex=\"()\"><xsl:matching-substring/></xsl:analyze-string>"
    )]
    [Arguments(
        "matching-substring",
        "select",
        "<xsl:analyze-string select=\"'a'\" regex=\"a\"><xsl:matching-substring select=\"1\"/></xsl:analyze-string>"
    )]
    [Arguments(
        "non-matching-substring",
        "select",
        "<xsl:analyze-string select=\"'a'\" regex=\"a\"><xsl:non-matching-substring select=\"1\"/></xsl:analyze-string>"
    )]
    [Arguments("sequence", "as", "<xsl:sequence select=\"1\" as=\"xs:integer\"/>")]
    public async Task Xslt4_AttributeNotRead_IsRejectedWithAnErrorThatNamesIt(
        string instruction,
        string attribute,
        string body
    )
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(attribute);

        var failure = Capture(() =>
            _ = SchemaValidator
                .ForSchematron(
                    Schema("xslt4", body).AsSpan(),
                    SchemaSystemId,
                    new SchematronCompileOptions(allowDynamicEvaluation: true)
                )
                .Build()
        );

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert
            .That(failure.Issues[0].Message)
            .IsEqualTo($"The XSLT 4.0 attribute '{attribute}' of 'xsl:{instruction}' is not supported.");
        await Assert.That(failure.Issues[0].Location.ToString()).StartsWith(SchemaSystemId);
    }

    [Test]
    public async Task Xslt4_DefaultNamespaceAny_IsRejectedWithAnErrorThatNamesIt()
    {
        var failure = Capture(() =>
            _ = SchemaValidator
                .ForSchematron(
                    Schema("xslt4", "<xsl:sequence select=\"1\" xpath-default-namespace=\"##any\"/>").AsSpan(),
                    SchemaSystemId,
                    new SchematronCompileOptions(allowDynamicEvaluation: true)
                )
                .Build()
        );

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert.That(failure.Issues[0].Message).Contains("'##any'").And.Contains("'xpath-default-namespace'");
    }

    [Test]
    public async Task Xslt3_DefaultNamespaceAny_StillCompiles(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var validator = await SchemaValidator
            .ForSchematron(
                Schema("xslt3", "<xsl:sequence select=\"1\" xpath-default-namespace=\"##any\"/>").AsSpan(),
                SchemaSystemId,
                new SchematronCompileOptions(allowDynamicEvaluation: true)
            )
            .BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    [Arguments("canonical")]
    [Arguments("escape-solidus")]
    [Arguments("json-lines")]
    [Arguments("indent-unit")]
    [Arguments("indent-attributes")]
    [Arguments("line-ending")]
    [Arguments("csv-header")]
    [Arguments("csv-quote-character")]
    [Arguments("csv-separator")]
    public async Task Xslt4_OutputSerializationParameterNotRead_IsRejectedWithAnErrorThatNamesIt(string attribute)
    {
        ArgumentNullException.ThrowIfNull(attribute);

        var failure = BuildOutputFailure("xslt4", $"{attribute}=\"yes\"");

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert
            .That(failure.Issues[0].Message)
            .IsEqualTo($"The XSLT 4.0 attribute '{attribute}' of 'xsl:output' is not supported.");
        await Assert.That(failure.Issues[0].Location.ToString()).StartsWith(SchemaSystemId);
    }

    [Test]
    public async Task Xslt4_OutputMethodCsv_IsRejectedWithAnErrorThatNamesIt()
    {
        var failure = BuildOutputFailure("xslt4", "method=\"csv\"");

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert
            .That(failure.Issues[0].Message)
            .IsEqualTo("The XSLT 4.0 method 'csv' of 'xsl:output' is not supported.");
    }

    [Test]
    [Arguments("canonical=\"yes\"")]
    [Arguments("json-lines=\"yes\"")]
    [Arguments("indent-unit=\"  \"")]
    [Arguments("csv-header=\"yes\"")]
    public async Task Xslt3_OutputSerializationParameterNotRead_StillCompiles(
        string attributes,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(attributes);

        cancellationToken.ThrowIfCancellationRequested();

        var validator = await SchemaValidator
            .ForSchematron(OutputSchema("xslt3", attributes).AsSpan(), SchemaSystemId)
            .BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    public async Task Xslt4_OutputWithSupportedParameters_StillCompiles(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var validator = await SchemaValidator
            .ForSchematron(OutputSchema("xslt4", "method=\"json\" indent=\"yes\"").AsSpan(), SchemaSystemId)
            .BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }

    private static string OutputSchema(string binding, string attributes) =>
        Wrap(
            $"<xsl:output {attributes}/><pattern><rule context=\"doc\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl}"
        );

    private static SchemaCompilationException BuildOutputFailure(string binding, string attributes) =>
        Capture(() =>
            _ = SchemaValidator.ForSchematron(OutputSchema(binding, attributes).AsSpan(), SchemaSystemId).Build()
        );

    [Test]
    [Arguments("<xsl:if test=\"true()\" then=\"1\"/>")]
    [Arguments("<xsl:if test=\"true()\" else=\"1\"/>")]
    [Arguments("<xsl:for-each select=\"(1, 2)\" separator=\",\"><xsl:sequence select=\".\"/></xsl:for-each>")]
    [Arguments("<xsl:apply-templates select=\"(1, 2)\" separator=\",\"/>")]
    [Arguments("<xsl:text cdata=\"yes\">a</xsl:text>")]
    [Arguments("<xsl:map duplicates=\"use-last\"><xsl:map-entry key=\"1\" select=\"1\"/></xsl:map>")]
    [Arguments("<xsl:sequence select=\"1\" as=\"xs:integer\"/>")]
    [Arguments("<xsl:evaluate xpath=\"'1'\" trusted=\"yes\"/>")]
    [Arguments("<xsl:choose><xsl:when test=\"false()\"/><xsl:otherwise select=\"1\"/></xsl:choose>")]
    [Arguments(
        "<xsl:analyze-string select=\"'a'\" regex=\"a\"><xsl:matching-substring select=\"1\"/></xsl:analyze-string>"
    )]
    public async Task Xslt3_AttributeNotRead_StillCompiles(string body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);

        cancellationToken.ThrowIfCancellationRequested();

        var validator = await SchemaValidator
            .ForSchematron(
                Schema("xslt3", body).AsSpan(),
                SchemaSystemId,
                new SchematronCompileOptions(allowDynamicEvaluation: true)
            )
            .BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    public async Task Xslt4_SupportedAttributes_StillCompile(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var validator = await Builder(
                Schema(
                    "xslt4",
                    "<xsl:if test=\"true()\"><xsl:sequence select=\"1\"/></xsl:if>"
                        + "<xsl:for-each select=\"(1, 2)\"><xsl:sequence select=\".\"/></xsl:for-each>"
                        + "<xsl:map><xsl:map-entry key=\"1\" select=\"1\"/></xsl:map>"
                        + "<xsl:value-of select=\"1\" separator=\",\"/>"
                )
            )
            .BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }
}
