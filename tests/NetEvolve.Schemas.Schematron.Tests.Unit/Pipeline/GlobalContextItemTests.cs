namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:global-context-item</c> (XSLT 3.0 section 6.6.3, #41): the <see langword="as"/> type and the <see langword="use"/> value are checked against the
/// validated document before the globals and the rules run.
/// </summary>
public class GlobalContextItemTests
{
    private const string Instance = "<doc/>";

    private static string Schema(string declarations) =>
        Wrap(
            declarations
                + "<pattern id=\"p\"><rule context=\"/*\"><assert test=\"true()\">Ok.</assert></rule></pattern>",
            " queryBinding=\"xslt3\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\""
        );

    [Test]
    [Arguments("<xsl:global-context-item/>")]
    [Arguments("<xsl:global-context-item use=\"required\"/>")]
    [Arguments("<xsl:global-context-item use=\"optional\" as=\"node()\"/>")]
    [Arguments("<xsl:global-context-item use=\"required\" as=\"document-node()\"/>")]
    [Arguments("<xsl:global-context-item as=\"document-node(element())\"/>")]
    [Arguments("<xsl:global-context-item use=\"absent\"/>")]
    public async Task Declaration_ThatTheDocumentSatisfies_Runs(string declaration)
    {
        var result = Validate(Build(Schema(declaration)), Instance);

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments("required", "element()")]
    [Arguments("optional", "xs:string")]
    public async Task Declaration_WithATypeTheDocumentDoesNotMatch_FailsTheRun(string use, string type)
    {
        var schema = Schema(
            $"<xsl:global-context-item use=\"{use}\" as=\"{type}\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"/>"
        );

        var result = Validate(Build(schema), Instance);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Any(issue => issue.Constraint == "XTTE3090")).IsTrue();
    }

    [Test]
    [Arguments("<xsl:global-context-item use=\"absent\" as=\"item()\"/>", "XTSE3089")]
    [Arguments("<xsl:global-context-item use=\"maybe\"/>", "XTSE0020")]
    [Arguments("<xsl:global-context-item as=\"1 +\"/>", "NES3202")]
    [Arguments("<xsl:global-context-item/><xsl:global-context-item use=\"required\"/>", "XTSE3087")]
    public async Task Declaration_ThatIsInvalid_FailsTheBuild(string declarations, string code)
    {
        var failure = BuildFailure(Schema(declarations));

        await Assert.That(failure.Message).Contains(code);
    }
}
