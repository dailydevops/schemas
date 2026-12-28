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
    }

    [Test]
    public async Task Message_InAKeyBody_IsAnInformationIssue()
    {
        var declarations =
            "<xsl:key name=\"k\" match=\"a\"><xsl:message>in key</xsl:message><xsl:sequence select=\"'v'\"/></xsl:key>";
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

    private static string[] Messages(ValidationResult result) =>
        result
            .Issues.Where(i => i.Code == SchematronDiagnosticCodes.XsltMessage)
            .Select(i => i.Message)
            .Distinct()
            .ToArray();

    [Test]
    [Arguments(
        "<xsl:call-template name=\"t\"/>",
        "<xsl:template name=\"t\"><xsl:message>in property</xsl:message></xsl:template>"
    )]
    [Arguments(
        "<xsl:apply-templates select=\".\"/>",
        "<xsl:template match=\"a\"><xsl:message>in property</xsl:message></xsl:template>"
    )]
    public async Task Message_ReachedFromAProperty_IsAnInformationIssue(string property, string declarations)
    {
        var schema = Wrap(
            declarations
                + "<pattern><rule context=\"a\"><assert test=\"false()\" properties=\"p\">Failed.</assert></rule></pattern>"
                + $"<properties><property id=\"p\">{property}</property></properties>",
            $" queryBinding=\"xslt3\" {Xsl}"
        );
        var result = Validate(Build(schema), "<a/>");

        await Assert.That(Messages(result)).IsEquivalentTo(["in property"]);
    }

    [Test]
    public async Task Message_InAGlobalVariableBody_IsAnInformationIssue()
    {
        var declarations =
            "<xsl:variable name=\"g\"><xsl:message>in global</xsl:message><xsl:sequence select=\"1\"/></xsl:variable>";
        var result = Validate(Inline(declarations, "$g = 1"), "<a/>");

        await Assert.That(Messages(result)).IsEquivalentTo(["in global"]);
    }

    [Test]
    public async Task Message_InAnAccumulatorRule_IsAnInformationIssue()
    {
        var declarations =
            "<xsl:accumulator name=\"c\" initial-value=\"0\"><xsl:accumulator-rule match=\"a\">"
            + "<xsl:message>in accumulator</xsl:message><xsl:sequence select=\"1\"/></xsl:accumulator-rule></xsl:accumulator>";
        var schema = Wrap(
            declarations
                + "<pattern><rule context=\"a\"><assert test=\"accumulator-after('c') = 1\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"xslt3\" {Xsl}"
        );
        var result = Validate(Build(schema), "<a/>");

        await Assert.That(Messages(result)).IsEquivalentTo(["in accumulator"]);
    }
}
