namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary><c>xsl:result-document</c> in a validation run, written through <see cref="ISchematronResultDocumentWriter"/> (#2717).</summary>
public class ResultDocumentWriterTests
{
    private sealed class RecordingWriter : ISchematronResultDocumentWriter
    {
        internal List<(string Path, string Method, string Text)> Documents { get; } = [];

        internal Exception? Failure { get; set; }

        public void Write(in SchematronResultDocument document, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Failure is not null)
            {
                throw Failure;
            }

            Documents.Add(
                (document.RelativePath, document.Method, Encoding.UTF8.GetString(document.Content.ToArray()))
            );
        }
    }

    private static string Schema(string property, string declarations = "", string extraAssert = "") =>
        "<schema xmlns=\"http://purl.oclc.org/dsdl/schematron\" queryBinding=\"xslt3\" "
        + "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\">"
        + declarations
        + "<pattern><rule context=\"/a\"><assert test=\"false()\" properties=\"p\">Failed.</assert>"
        + extraAssert
        + "</rule></pattern><properties><property id=\"p\">"
        + property
        + "</property></properties></schema>";

    private static string Document(string href, string body = "<x xmlns=\"\"/>") =>
        $"<xsl:result-document href=\"{href}\">{body}</xsl:result-document>";

    private static (ValidationResult Result, RecordingWriter Writer) Run(
        string schema,
        SchematronResultDocumentLimits? limits = null,
        Exception? failure = null,
        string instance = "<a/>"
    )
    {
        var writer = new RecordingWriter { Failure = failure };
        var validator = Builder(schema).WithResultDocumentWriter(writer, limits).Build();
        return (validator.Validate(instance.AsSpan()), writer);
    }

    private static string Codes(ValidationResult result) =>
        string.Join(" ", result.Issues.Select(issue => $"{issue.Code}:{issue.Constraint}"));

    [Test]
    public async Task Build_WithoutAWriter_IsUnsupported()
    {
        var failure = BuildFailure(Schema(Document("out.xml")));

        _ = await Assert.That(failure.Message).Contains("NES3204");
    }

    [Test]
    public async Task Validate_WithAFinding_WritesTheSerializedDocument()
    {
        var (_, writer) = Run(Schema(Document("sub/out.xml", "<x xmlns=\"\" v=\"1\"/>")));

        _ = await Assert.That(writer.Documents.Count).IsEqualTo(1);
        _ = await Assert.That(writer.Documents[0].Path).IsEqualTo("sub/out.xml");
        _ = await Assert.That(writer.Documents[0].Method).IsEqualTo("xml");
        _ = await Assert.That(writer.Documents[0].Text).EndsWith("<x v=\"1\"/>");
    }

    [Test]
    public async Task Validate_WithOutputDeclarations_AppliesTheSelectedDefinition()
    {
        var (_, writer) = Run(
            Schema(
                "<xsl:result-document href=\"out.txt\" format=\"t\">a<b xmlns=\"\">b</b></xsl:result-document>",
                "<xsl:output name=\"t\" method=\"text\"/>"
            )
        );

        _ = await Assert.That(writer.Documents[0].Method).IsEqualTo("text");
        _ = await Assert.That(writer.Documents[0].Text).IsEqualTo("ab");
    }

    [Test]
    public async Task Validate_WithoutAFinding_WritesNothing()
    {
        var (result, writer) = Run(Schema(Document("out.xml")), instance: "<b/>");

        _ = await Assert.That(result.IsValid).IsTrue();
        _ = await Assert.That(writer.Documents).IsEmpty();
    }

    [Test]
    [Arguments("")]
    [Arguments("/etc/passwd")]
    [Arguments("../out.xml")]
    [Arguments("a/../../out.xml")]
    [Arguments("./out.xml")]
    [Arguments("a//out.xml")]
    [Arguments("a/")]
    [Arguments("a\\out.xml")]
    [Arguments("C:/out.xml")]
    [Arguments("file:///tmp/out.xml")]
    [Arguments("//host/out.xml")]
    [Arguments("%2e%2e/out.xml")]
    [Arguments("out.xml?q")]
    [Arguments("out.xml#f")]
    [Arguments("a&#9;b")]
    public async Task Validate_WithAnUnsafeHref_DoesNotReachTheWriter(string href)
    {
        var (result, writer) = Run(Schema(Document(href)));

        _ = await Assert.That(Codes(result)).Contains(SchematronDiagnosticCodes.EvaluationFailed.ToString());
        _ = await Assert.That(writer.Documents).IsEmpty();
    }

    [Test]
    public async Task Validate_WithoutAnHref_DoesNotReachTheWriter()
    {
        var (result, writer) = Run(Schema("<xsl:result-document><xsl:text>a</xsl:text></xsl:result-document>"));

        _ = await Assert.That(Codes(result)).Contains(SchematronDiagnosticCodes.EvaluationFailed.ToString());
        _ = await Assert.That(writer.Documents).IsEmpty();
    }

    [Test]
    public async Task Validate_WithOnePathTwice_IsXtde1490AndWritesNothing()
    {
        var (result, writer) = Run(Schema(Document("out.xml") + Document("OUT.xml")));

        _ = await Assert.That(Codes(result)).Contains("XTDE1490");
        _ = await Assert.That(writer.Documents).IsEmpty();
    }

    [Test]
    public async Task Validate_AboveTheDocumentLimit_FailsAndWritesNothing()
    {
        var (result, writer) = Run(
            Schema(Document("1.xml") + Document("2.xml")),
            new SchematronResultDocumentLimits(maxDocuments: 1)
        );

        _ = await Assert.That(Codes(result)).Contains(SchematronDiagnosticCodes.EvaluationLimitStop.ToString());
        _ = await Assert.That(writer.Documents).IsEmpty();
    }

    [Test]
    public async Task Validate_AboveTheSizeLimit_FailsAndWritesNothing()
    {
        var (result, writer) = Run(Schema(Document("1.xml")), new SchematronResultDocumentLimits(maxTotalSize: 8));

        _ = await Assert.That(Codes(result)).Contains(SchematronDiagnosticCodes.EvaluationLimitStop.ToString());
        _ = await Assert.That(writer.Documents).IsEmpty();
    }

    [Test]
    public async Task Validate_WithALaterDynamicError_WritesNothing()
    {
        var (result, writer) = Run(
            Schema(Document("out.xml"), extraAssert: "<assert test=\"1 idiv 0\">Error.</assert>")
        );

        _ = await Assert.That(Codes(result)).Contains("FOAR0001");
        _ = await Assert.That(writer.Documents).IsEmpty();
    }

    [Test]
    public async Task Validate_InAVariable_IsXtde1480()
    {
        var (result, writer) = Run(
            Schema(
                "<xsl:if test=\"true()\"><xsl:variable name=\"v\">" + Document("out.xml") + "</xsl:variable></xsl:if>"
            )
        );

        _ = await Assert.That(Codes(result)).Contains("XTDE1480");
        _ = await Assert.That(writer.Documents).IsEmpty();
    }

    [Test]
    public async Task Validate_InAFunction_IsXtde1480()
    {
        var (result, writer) = Run(
            Schema(
                "<xsl:value-of select=\"f:w()\" xmlns:f=\"urn:f\"/>",
                "<ns prefix=\"f\" uri=\"urn:f\"/><xsl:function name=\"f:w\" xmlns:f=\"urn:f\">"
                    + Document("out.xml")
                    + "</xsl:function>"
            )
        );

        _ = await Assert.That(Codes(result)).Contains("XTDE1480");
        _ = await Assert.That(writer.Documents).IsEmpty();
    }

    [Test]
    public async Task Validate_InACalledNamedTemplate_WritesTheDocument()
    {
        var (_, writer) = Run(
            Schema(
                "<xsl:call-template name=\"t\"/>",
                "<xsl:template name=\"t\">" + Document("out.xml") + "</xsl:template>"
            )
        );

        _ = await Assert.That(writer.Documents.Count).IsEqualTo(1);
        _ = await Assert.That(writer.Documents[0].Path).IsEqualTo("out.xml");
    }

    [Test]
    public async Task Validate_InAnAppliedTemplateRule_WritesTheDocument()
    {
        var (_, writer) = Run(
            Schema(
                "<xsl:apply-templates select=\".\"><xsl:with-param name=\"n\" select=\"'out.xml'\"/></xsl:apply-templates>",
                "<xsl:template match=\"a\"><xsl:param name=\"n\"/>" + Document("{$n}") + "</xsl:template>"
            )
        );

        _ = await Assert.That(writer.Documents.Count).IsEqualTo(1);
        _ = await Assert.That(writer.Documents[0].Path).IsEqualTo("out.xml");
    }

    [Test]
    public async Task Build_WithAnUnknownTemplateInAProperty_Fails()
    {
        var failure = BuildFailure(Schema("<xsl:call-template name=\"missing\"/>"));

        _ = await Assert.That(failure.Message).Contains("NES3006");
    }

    [Test]
    [Arguments("<xsl:value-of>{0}</xsl:value-of>")]
    [Arguments("<xsl:for-each select=\".\"><xsl:sort>{0}</xsl:sort></xsl:for-each>")]
    public async Task Validate_InTemporaryOutputState_IsXtde1480(string wrapper)
    {
        ArgumentNullException.ThrowIfNull(wrapper);
        var property = wrapper.Replace("{0}", Document("out.xml"), StringComparison.Ordinal);

        var (result, writer) = Run(Schema(property));

        _ = await Assert.That(Codes(result)).Contains("XTDE1480");
        _ = await Assert.That(writer.Documents).IsEmpty();
    }

    [Test]
    public async Task Validate_WithAFailingWriter_ReportsAnError()
    {
        var (result, _) = Run(Schema(Document("out.xml")), failure: new InvalidOperationException("no"));

        _ = await Assert.That(result.IsValid).IsFalse();
        _ = await Assert.That(Codes(result)).Contains(SchematronDiagnosticCodes.ResultDocumentWriteFailed.ToString());
    }

    [Test]
    [Arguments("xslt3", false)]
    [Arguments("xslt4", true)]
    public async Task Validate_WithTheXhtmlMethod_IndentsByDefaultOnlyUnderXslt4(string binding, bool indented)
    {
        var schema = Schema(
                "<xsl:result-document href=\"out.html\" method=\"xhtml\"><div xmlns=\"\"><div><div/></div></div></xsl:result-document>"
            )
            .Replace("xslt3", binding, StringComparison.Ordinal);

        var (_, writer) = Run(schema);

        _ = await Assert.That(writer.Documents.Count).IsEqualTo(1);
        _ = await Assert.That(writer.Documents[0].Text.Contains('\n', StringComparison.Ordinal)).IsEqualTo(indented);
    }

    [Test]
    public async Task Constructor_WithAnUnsafePath_Throws() =>
        _ = await Assert
            .That(() => new SchematronResultDocument("../x", "xml", ReadOnlyMemory<byte>.Empty))
            .Throws<ArgumentException>();
}
