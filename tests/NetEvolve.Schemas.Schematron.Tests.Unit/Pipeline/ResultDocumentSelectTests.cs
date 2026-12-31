namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The XSLT 4.0 <see langword="select"/> attribute of <c>xsl:result-document</c> (#2906).</summary>
public class ResultDocumentSelectTests
{
    private sealed class RecordingWriter : ISchematronResultDocumentWriter
    {
        internal List<(string Method, string Text)> Documents { get; } = [];

        public void Write(in SchematronResultDocument document, CancellationToken cancellationToken) =>
            Documents.Add((document.Method, Encoding.UTF8.GetString(document.Content.ToArray())));
    }

    private static string Schema(string property, string binding = "xslt4") =>
        $"<schema xmlns=\"http://purl.oclc.org/dsdl/schematron\" queryBinding=\"{binding}\" "
        + "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\">"
        + "<pattern><rule context=\"/a\"><assert test=\"false()\" properties=\"p\">Failed.</assert></rule></pattern>"
        + "<properties><property id=\"p\">"
        + property
        + "</property></properties></schema>";

    private static (ValidationResult Result, RecordingWriter Writer) Run(string schema)
    {
        var writer = new RecordingWriter();
        var validator = Builder(schema).WithResultDocumentWriter(writer).Build();
        return (validator.Validate("<a><b v=\"1\"/><b v=\"2\"/></a>".AsSpan()), writer);
    }

    [Test]
    [Arguments("method=\"text\"", "/a/b/@v/string()", "text", "1 2")]
    [Arguments("method=\"text\" item-separator=\"|\"", "1 to 3", "text", "1|2|3")]
    [Arguments("method=\"xml\" omit-xml-declaration=\"yes\"", "/a/b[1]", "xml", "<b v=\"1\"/>")]
    [Arguments("", "map{'k':1}", "json", "{\"k\":1}")]
    [Arguments("method=\"text\"", "()", "text", "")]
    public async Task Validate_WithSelect_SerializesTheValue(
        string attributes,
        string select,
        string method,
        string text
    )
    {
        var (_, writer) = Run(Schema($"<xsl:result-document href=\"out\" {attributes} select=\"{select}\"/>"));

        _ = await Assert.That(writer.Documents.Count).IsEqualTo(1);
        _ = await Assert.That(writer.Documents[0].Method).IsEqualTo(method);
        _ = await Assert.That(writer.Documents[0].Text).IsEqualTo(text);
    }

    [Test]
    [Arguments("method=\"csv\"", "(['a','b'], ['c','d'])", "csv", "a,b\nc,d\n")]
    [Arguments("method=\"csv\" csv-separator=\" \"", "['a','b']", "csv", "a b\n")]
    [Arguments("method=\"json\" escape-solidus=\"no\"", "'a/b'", "json", "\"a/b\"")]
    [Arguments("method=\"json\" json-lines=\"yes\"", "(1, 2)", "json", "1\n2")]
    [Arguments("method=\"json\" canonical=\"yes\"", "map{'b':1.0e0,'a':'x/y'}", "json", "{\"a\":\"x/y\",\"b\":1}")]
    [Arguments(
        "method=\"xml\" canonical=\"yes\" indent=\"yes\"",
        "parse-xml('&lt;r b=&quot;1&quot; a=&quot;2&quot;>&lt;c/>&lt;/r>')",
        "xml",
        "<r a=\"2\" b=\"1\"><c></c></r>"
    )]
    [Arguments(
        "method=\"xml\" omit-xml-declaration=\"yes\" indent=\"yes\" indent-unit=\"    \"",
        "parse-xml('&lt;r>&lt;c/>&lt;/r>')",
        "xml",
        "<r>\n    <c/>\n</r>"
    )]
    public async Task Validate_WithXslt4Parameters_AppliesThem(
        string attributes,
        string select,
        string method,
        string text
    )
    {
        var (_, writer) = Run(Schema($"<xsl:result-document href=\"out\" {attributes} select=\"{select}\"/>"));

        _ = await Assert.That(writer.Documents.Count).IsEqualTo(1);
        _ = await Assert.That(writer.Documents[0].Method).IsEqualTo(method);
        _ = await Assert.That(writer.Documents[0].Text).IsEqualTo(text);
    }

    [Test]
    public async Task Validate_WithCanonicalThatCannotBeProduced_ReportsTheErrorAndWritesNothing()
    {
        var (result, writer) = Run(Schema("<xsl:result-document href=\"out\" canonical=\"yes\" select=\"'x'\"/>"));

        _ = await Assert
            .That(result.Issues.Any(issue => issue.Message.Contains("canonical form", StringComparison.Ordinal)))
            .IsTrue();
        _ = await Assert.That(writer.Documents).IsEmpty();
    }

    [Test]
    public async Task Validate_UnderXslt3_IgnoresCanonical()
    {
        var (_, writer) = Run(
            Schema(
                "<xsl:result-document href=\"out\" method=\"text\" canonical=\"yes\">c</xsl:result-document>",
                "xslt3"
            )
        );

        _ = await Assert.That(writer.Documents[0].Text).IsEqualTo("c");
    }

    [Test]
    public async Task Validate_WithSelectThatFails_ReportsTheErrorAndWritesNothing()
    {
        var (result, writer) = Run(Schema("<xsl:result-document href=\"out\" select=\"1 idiv 0\"/>"));

        _ = await Assert.That(result.Issues.Any(issue => issue.Constraint == "FOAR0001")).IsTrue();
        _ = await Assert.That(writer.Documents).IsEmpty();
    }

    [Test]
    public async Task Build_WithSelectAndContent_IsXtse3185()
    {
        var schema = Schema("<xsl:result-document href=\"out\" select=\"1\">x</xsl:result-document>");

        var failure = Capture(() => Run(schema));

        _ = await Assert.That(failure.Message).Contains("not both");
    }

    [Test]
    public async Task Validate_UnderXslt3_IgnoresSelect()
    {
        var (_, writer) = Run(
            Schema("<xsl:result-document href=\"out\" method=\"text\" select=\"'s'\">c</xsl:result-document>", "xslt3")
        );

        _ = await Assert.That(writer.Documents[0].Text).IsEqualTo("c");
    }

    [Test]
    public async Task Validate_WithSelectOverTheSequenceLimit_ReportsTheLimitAndWritesNothing()
    {
        var (result, writer) = Run(Schema("<xsl:result-document href=\"out\" select=\"1 to 1000001\"/>"));

        _ = await Assert
            .That(
                result.Issues.Any(issue =>
                    issue.Message.Contains("xsl:result-document has more than", StringComparison.Ordinal)
                )
            )
            .IsTrue();
        _ = await Assert.That(writer.Documents).IsEmpty();
    }
}
