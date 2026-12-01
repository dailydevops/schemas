namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The diagnostic channel of <c>xsl:message</c> (#683): every message is an information issue and does not change the validity.
/// </summary>
public class MessageOutputTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static ISchematronValidator Inline(string declarations, string test) =>
        Build(
            Wrap(
                "<ns prefix=\"f\" uri=\"urn:f\"/>"
                    + declarations
                    + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
            )
        );

    private const string Function =
        "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:message>hello <xsl:value-of select=\"'x'\"/></xsl:message><xsl:sequence select=\"1\"/></xsl:function>";

    [Test]
    public async Task Message_InAFunction_IsAnInformationIssueAndValidityIsUnchanged()
    {
        var result = Validate(Inline(Function, "f:run(.) = 1"), "<a/>");
        var issue = result.Issues.Single();

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(issue.Severity).IsEqualTo(IssueSeverity.Information);
        await Assert.That(issue.Code).IsEqualTo(SchematronDiagnosticCodes.XsltMessage);
        await Assert.That(issue.Message).IsEqualTo("hello x");
        await Assert.That(issue.Location).IsNotNull();
    }

    [Test]
    public async Task Message_InAKeyBody_IsAnInformationIssue()
    {
        var declarations = "<xsl:key name=\"k\" match=\"a\" use=\"'v'\"><xsl:message>in key</xsl:message></xsl:key>";
        var result = Validate(Inline(declarations, "count(key('k', 'v')) = 1"), "<a/>");

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(result.Issues.Any(i => i.Code == SchematronDiagnosticCodes.XsltMessage)).IsTrue();
    }

    [Test]
    public async Task Message_WithTerminate_KeepsTheErrorAndAddsTheInformationIssue()
    {
        var declarations =
            "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:message terminate=\"yes\">stop</xsl:message><xsl:sequence select=\"1\"/></xsl:function>";
        var result = Validate(Inline(declarations, "f:run(.) = 1"), "<a/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert
            .That(result.Issues.Any(i => i.Code == SchematronDiagnosticCodes.XsltMessage && i.Message == "stop"))
            .IsTrue();
    }
}
