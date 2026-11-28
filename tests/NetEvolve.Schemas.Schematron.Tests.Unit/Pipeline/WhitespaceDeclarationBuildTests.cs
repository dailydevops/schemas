namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The compile of <c>xsl:strip-space</c> and <c>xsl:preserve-space</c> (#36): the <c>elements</c> attribute and its errors.</summary>
public class WhitespaceDeclarationBuildTests
{
    private static string Schema(string declaration) =>
        Wrap(
            declaration
                + "<pattern id=\"p\"><rule context=\"doc\"><assert test=\"true()\">Ok.</assert></rule></pattern>",
            " queryBinding=\"xslt2\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\""
        );

    [Test]
    [Arguments("<xsl:strip-space elements=\"a *:b c:* Q{urn:x}d Q{urn:x}* *\" xmlns:c=\"urn:c\"/>")]
    [Arguments("<xsl:preserve-space elements=\"a\"/>")]
    public async Task Elements_ThatAreNameTests_Build(string declaration) =>
        await Assert.That(Build(Schema(declaration))).IsNotNull();

    [Test]
    [Arguments("<xsl:strip-space/>", "NES3005")]
    [Arguments("<xsl:preserve-space/>", "NES3005")]
    [Arguments("<xsl:strip-space elements=\"\"/>", "NES3006")]
    [Arguments("<xsl:strip-space elements=\"1a\"/>", "NES3006")]
    [Arguments("<xsl:strip-space elements=\"a:\"/>", "NES3006")]
    [Arguments("<xsl:strip-space elements=\"Q{urn:x\"/>", "NES3006")]
    [Arguments("<xsl:strip-space elements=\"zz:a\"/>", "NES3006")]
    [Arguments("<xsl:strip-space elements=\"zz:*\"/>", "NES3006")]
    public async Task Elements_ThatAreMissingOrInvalid_FailTheBuild(string declaration, string code)
    {
        var failure = BuildFailure(Schema(declaration));

        await Assert.That(failure.Message).Contains(code);
    }
}
