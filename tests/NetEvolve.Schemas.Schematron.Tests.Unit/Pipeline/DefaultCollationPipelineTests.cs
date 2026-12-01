namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>default-collation</c> on every XSLT element of a schema (XSLT 2.0 section 3.6.1, #1576): the codepoint collation is the one that the
/// built-in binding supports, and a list without it is the unsupported construct error.
/// </summary>
public class DefaultCollationPipelineTests
{
    private const string Codepoint = "http://www.w3.org/2005/xpath-functions/collation/codepoint";

    private const string HtmlAscii = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";

    private const string Attributes =
        " queryBinding=\"xslt2\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:f=\"urn:f\"";

    private static string Schema(string function) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
                + function
                + "<pattern id=\"p\"><rule context=\"doc\"><assert test=\"f:x() = 1\">Failed.</assert></rule></pattern>",
            Attributes
        );

    private static string Function(string attribute) =>
        $"<xsl:function name=\"f:x\"{attribute}><xsl:sequence select=\"if ('a' lt 'b') then 1 else 0\"/></xsl:function>";

    [Test]
    public async Task XsltElement_WithTheCodepointCollation_IsAccepted() =>
        await Assert
            .That(
                Validate(
                    Builder(
                            Schema(Function($" default-collation=\"urn:other {Codepoint}\"")),
                            "file:///schemas/rules.sch"
                        )
                        .BuildNow(),
                    "<doc/>"
                ).IsValid
            )
            .IsTrue();

    [Test]
    public async Task XsltElement_WithOnlyUnsupportedCollations_FailsTheBuild()
    {
        var failure = BuildFailure(Schema(Function(" default-collation=\"urn:a urn:b\"")), "file:///schemas/rules.sch");

        await Assert.That(failure.Message).Contains("NES3204");
    }

    [Test]
    public async Task XsltElement_WithTheHtmlAsciiCollation_ComparesStringsCaseBlind()
    {
        var schema = Schema(
            $"<xsl:function name=\"f:x\" default-collation=\"{HtmlAscii}\"><xsl:sequence select=\"if ('A' eq 'a') then 1 else 0\"/></xsl:function>"
        );

        await Assert.That(Validate(Builder(schema, "file:///schemas/rules.sch").BuildNow(), "<doc/>").IsValid).IsTrue();
    }

    [Test]
    public async Task XsltElement_WithoutTheCollation_ComparesStringsByCodepoint()
    {
        var schema = Schema(
            "<xsl:function name=\"f:x\"><xsl:sequence select=\"if ('A' eq 'a') then 1 else 0\"/></xsl:function>"
        );

        await Assert
            .That(Validate(Builder(schema, "file:///schemas/rules.sch").BuildNow(), "<doc/>").IsValid)
            .IsFalse();
    }
}
