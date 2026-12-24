namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:apply-imports</c> and <c>xsl:next-match</c> pass the non-tunnel parameters of their own invocation on under an effective
/// version of 4.0 or greater (#2912, XSLT 4.0 draft, "Overriding Template Rules", qtspecs issue 1861); <c>version="3.0"</c> on the
/// instruction or an ancestor restores the 3.0 behavior, and an explicit <c>xsl:with-param</c> wins.
/// </summary>
public class ApplyImportsParametersTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private const string Run =
        "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/*\"><xsl:with-param name=\"p\" select=\"'passed'\"/></xsl:apply-templates></xsl:function>";

    // The imported rule declares a default for p; the overriding rule is invoked with p and calls on.
    private const string Lib =
        "<xsl:stylesheet version=\"4.0\" "
        + Xsl
        + "><xsl:template match=\"b\"><xsl:param name=\"p\" select=\"'default'\"/>lib:<xsl:value-of select=\"$p\"/></xsl:template></xsl:stylesheet>";

    private static string Overriding(string instruction, string templateAttributes = "") =>
        "<xsl:import href=\"lib.xsl\"/>"
        + $"<xsl:template match=\"b\" {templateAttributes}><xsl:param name=\"p\"/>{instruction}</xsl:template>";

    private static async Task Check(string body, string expected, string binding = "xslt4")
    {
        var resolver = new InMemoryResourceResolver();
        _ = resolver.Add("file:///lib.xsl", Encoding.UTF8.GetBytes(Lib));
        var principal = Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
                + body
                + Run
                + $"<pattern><rule context=\"a\"><assert test=\"string-join(f:run(.), '') = '{expected}'\">Got: <value-of select=\"string-join(f:run(.), '')\"/></assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );
        var result = Validate(Builder(principal).WithResolver(resolver).BuildNow(), "<a><b/></a>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task ApplyImports_PassesTheParametersOnUnderVersion40() =>
        await Check(Overriding("<xsl:apply-imports/>"), "lib:passed");

    [Test]
    public async Task ApplyImports_DoesNotPassThemOnWithVersion30OnAnAncestor() =>
        await Check(Overriding("<xsl:apply-imports/>", "version=\"3.0\""), "lib:default");

    [Test]
    public async Task ApplyImports_DoesNotPassThemOnWithVersion30OnTheInstruction() =>
        await Check(Overriding("<xsl:apply-imports version=\"3.0\"/>"), "lib:default");

    [Test]
    public async Task ApplyImports_ExplicitWithParamWins() =>
        await Check(
            Overriding("<xsl:apply-imports><xsl:with-param name=\"p\" select=\"'explicit'\"/></xsl:apply-imports>"),
            "lib:explicit"
        );

    [Test]
    public async Task ApplyImports_DoesNotPassThemOnUnderXslt3() =>
        await Check(Overriding("<xsl:apply-imports/>"), "lib:default", binding: "xslt3");

    [Test]
    public async Task NextMatch_PassesTheParametersOnUnderVersion40() =>
        await Check(Overriding("<xsl:next-match/>"), "lib:passed");

    [Test]
    public async Task NextMatch_DoesNotPassThemOnWithVersion30OnAnAncestor() =>
        await Check(Overriding("<xsl:next-match/>", "version=\"3.0\""), "lib:default");

    [Test]
    public async Task NextMatch_ExplicitWithParamWins() =>
        await Check(
            Overriding("<xsl:next-match><xsl:with-param name=\"p\" select=\"'explicit'\"/></xsl:next-match>"),
            "lib:explicit"
        );

    [Test]
    public async Task NextMatch_DoesNotPassThemOnUnderXslt3() =>
        await Check(Overriding("<xsl:next-match/>"), "lib:default", binding: "xslt3");
}
