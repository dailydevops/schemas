namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:namespace-alias</c> (#35, XSLT 2.0 section 11.1.4): the namespace of a literal result element, its attributes, and its
/// namespace nodes is rewritten, the declaration of the higher import precedence wins, and its errors fail the build.
/// </summary>
public class NamespaceAliasTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string XslUri = "http://www.w3.org/1999/XSL/Transform";

    private static string Sheet(string attributes, string body) =>
        $"<xsl:stylesheet version=\"2.0\" {Xsl} xmlns:f=\"urn:f\" {attributes}>{body}</xsl:stylesheet>";

    private static string Principal(string body) =>
        Wrap(
            $"<ns prefix=\"f\" uri=\"urn:f\"/>{body}",
            $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:axsl=\"urn:alias\" xmlns:other=\"urn:other\""
        );

    private static string Rule(string test) =>
        $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>";

    // The literal result element of the function body is in the namespace of the alias, with one attribute in it.
    private const string Make =
        "<xsl:function name=\"f:make\"><axsl:template match=\"x\" axsl:mode=\"m\"/></xsl:function>";

    private static ValidationResult Run(string declarations, string test) =>
        Validate(Build(Principal(declarations + Rule(test))), "<a/>");

    [Test]
    public async Task LiteralElement_WithoutAnAlias_KeepsItsNamespace()
    {
        var result = Run(Make, "namespace-uri(f:make()) = 'urn:alias'");

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task LiteralElement_InTheAliasedNamespace_GetsTheResultNamespace()
    {
        var result = Run(
            $"<xsl:namespace-alias stylesheet-prefix=\"axsl\" result-prefix=\"xsl\"/>{Make}",
            $"namespace-uri(f:make()) = '{XslUri}' and local-name(f:make()) = 'template' and name(f:make()) = 'xsl:template'"
        );

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task LiteralAttribute_InTheAliasedNamespace_GetsTheResultNamespace()
    {
        var result = Run(
            $"<xsl:namespace-alias stylesheet-prefix=\"axsl\" result-prefix=\"xsl\"/>{Make}",
            $"namespace-uri(f:make()/@*[local-name() = 'mode']) = '{XslUri}' and namespace-uri(f:make()/@match) = ''"
        );

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task NamespaceNode_OfTheAliasedNamespace_IsReplaced()
    {
        var result = Run(
            "<xsl:namespace-alias stylesheet-prefix=\"axsl\" result-prefix=\"xsl\"/>"
                + "<xsl:function name=\"f:make\"><axsl:template/></xsl:function>",
            "not('axsl' = in-scope-prefixes(f:make())) and namespace-uri-for-prefix('xsl', f:make()) = 'http://www.w3.org/1999/XSL/Transform'"
        );

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task LiteralElement_InAnotherNamespace_IsNotRewritten()
    {
        var result = Run(
            "<xsl:namespace-alias stylesheet-prefix=\"axsl\" result-prefix=\"xsl\"/>"
                + "<xsl:function name=\"f:make\"><other:template/></xsl:function>",
            "namespace-uri(f:make()) = 'urn:other'"
        );

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task DefaultNamespace_AsStylesheetPrefix_IsAliased()
    {
        var validator = FromModule(
            Sheet(
                "xmlns=\"urn:alias\"",
                "<xsl:namespace-alias stylesheet-prefix=\"#default\" result-prefix=\"xsl\"/>"
                    + "<xsl:function name=\"f:make\"><template/></xsl:function>"
            ),
            $"namespace-uri(f:make()) = '{XslUri}'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task DefaultNamespace_AsResultPrefix_IsTheNamespaceOfTheResult()
    {
        var validator = FromModule(
            Sheet(
                "xmlns=\"urn:out\" xmlns:axsl=\"urn:alias\"",
                "<xsl:namespace-alias stylesheet-prefix=\"axsl\" result-prefix=\"#default\"/>"
                    + "<xsl:function name=\"f:make\"><axsl:template/></xsl:function>"
            ),
            "namespace-uri(f:make()) = 'urn:out' and name(f:make()) = 'template'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task DefaultNamespace_AsResultPrefix_WithoutADefaultNamespace_IsTheNullNamespace()
    {
        var validator = FromModule(
            Sheet(
                "xmlns:axsl=\"urn:alias\"",
                "<xsl:namespace-alias stylesheet-prefix=\"axsl\" result-prefix=\"#default\"/>"
                    + "<xsl:function name=\"f:make\"><axsl:e/></xsl:function>"
            ),
            "namespace-uri(f:make()) = '' and name(f:make()) = 'e'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task DefaultNamespace_AsStylesheetPrefix_WithoutADefaultNamespace_AliasesTheNullNamespace()
    {
        var validator = FromModule(
            Sheet(
                "xmlns:axsl=\"urn:alias\"",
                "<xsl:namespace-alias stylesheet-prefix=\"#default\" result-prefix=\"axsl\"/>"
                    + "<xsl:function name=\"f:make\"><e attr=\"1\"/></xsl:function>"
            ),
            "namespace-uri(f:make()) = 'urn:alias' and namespace-uri(f:make()/@attr) = ''"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Alias_OfAnImportedModule_AppliesToTheSchema()
    {
        var validator = FromModule(
            Sheet(
                "xmlns:axsl=\"urn:alias\"",
                "<xsl:namespace-alias stylesheet-prefix=\"axsl\" result-prefix=\"xsl\"/>"
            ),
            $"namespace-uri(f:make()) = '{XslUri}'",
            Make
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Alias_OfTheHigherImportPrecedence_Wins()
    {
        var validator = FromModule(
            Sheet(
                "xmlns:axsl=\"urn:alias\"",
                "<xsl:namespace-alias stylesheet-prefix=\"axsl\" result-prefix=\"xsl\"/>"
            ),
            "namespace-uri(f:make()) = 'urn:other'",
            $"<xsl:namespace-alias stylesheet-prefix=\"axsl\" result-prefix=\"other\"/>{Make}"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("<xsl:namespace-alias result-prefix=\"xsl\"/>", "NES3005")]
    [Arguments("<xsl:namespace-alias stylesheet-prefix=\"axsl\"/>", "NES3005")]
    [Arguments("<xsl:namespace-alias stylesheet-prefix=\"zz\" result-prefix=\"xsl\"/>", "NES3006")]
    [Arguments("<xsl:namespace-alias stylesheet-prefix=\"axsl\" result-prefix=\"zz\"/>", "NES3006")]
    [Arguments(
        "<xsl:namespace-alias stylesheet-prefix=\"axsl\" result-prefix=\"xsl\"/><xsl:namespace-alias stylesheet-prefix=\"axsl\" result-prefix=\"other\"/>",
        "XTSE0810"
    )]
    public async Task InvalidDeclaration_FailsTheBuild(string declaration, string expected)
    {
        var failure = BuildFailure(Principal(declaration + Rule("true()")));

        await Assert
            .That($"{failure.Message}|{string.Join("|", failure.Issues.Select(issue => issue.Constraint))}")
            .Contains(expected);
    }

    private static ISchematronValidator FromModule(string module, string test, string? principalBody = null) =>
        Builder(Principal($"<xsl:import href=\"lib.xsl\"/>{principalBody}{Rule(test)}"))
            .WithResolver(new InMemoryResourceResolver().Add("file:///lib.xsl", Encoding.UTF8.GetBytes(module)))
            .BuildNow();
}
