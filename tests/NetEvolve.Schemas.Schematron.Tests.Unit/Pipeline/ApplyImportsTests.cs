namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:apply-imports</c> (XSLT 2.0 section 6.6, #17): a template rule overrides one of an imported module and calls it again. The
/// current template rule picks the rules of the modules that its own module imports, directly or indirectly.
/// </summary>
public class ApplyImportsTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";

    private static string Principal(string body) =>
        Wrap(Ns + body, $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\"");

    private static string Module(string body) => $"<xsl:stylesheet version=\"2.0\" {Xsl}>{body}</xsl:stylesheet>";

    private static string Tpl(string match, string body) => $"<xsl:template match=\"{match}\">{body}</xsl:template>";

    private const string Run =
        "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/*\"/></xsl:function>";

    private static string Rule(string expected) =>
        $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"string-join(f:run(.), '') = '{expected}'\">Got: <value-of select=\"string-join(f:run(.), '')\"/></assert></rule></pattern>";

    private static ISchematronValidator Schema(string principal, params (string Uri, string Body)[] modules)
    {
        var resolver = new InMemoryResourceResolver();
        foreach (var (uri, body) in modules)
        {
            _ = resolver.Add("file:///" + uri, Encoding.UTF8.GetBytes(Module(body)));
        }

        return Builder(principal).WithResolver(resolver).BuildNow();
    }

    private static async Task AssertValid(ISchematronValidator validator, string instruction = "<a><b/></a>")
    {
        var result = Validate(validator, instruction);

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task ApplyImports_CallsTheOverriddenRuleOfTheImportedModule() =>
        await AssertValid(
            Schema(
                Principal($"<xsl:import href=\"lib.xsl\"/>{Tpl("b", "[<xsl:apply-imports/>]")}{Run}{Rule("[lib]")}"),
                ("lib.xsl", Tpl("b", "lib"))
            )
        );

    [Test]
    public async Task ApplyImports_IgnoresARuleOfTheSameModule() =>
        await AssertValid(
            Schema(
                Principal(
                    $"<xsl:import href=\"lib.xsl\"/>{Tpl("b", "top")}{Tpl("b", "[<xsl:apply-imports/>]")}{Run}{Rule("[lib]")}"
                ),
                ("lib.xsl", Tpl("b", "lib"))
            )
        );

    [Test]
    public async Task ApplyImports_ChainsThroughTheLevelsOfAnImportTree() =>
        await AssertValid(
            Schema(
                Principal($"<xsl:import href=\"a.xsl\"/>{Tpl("b", "p(<xsl:apply-imports/>)")}{Run}{Rule("p(a(z))")}"),
                ("a.xsl", $"<xsl:import href=\"z.xsl\"/>{Tpl("b", "a(<xsl:apply-imports/>)")}"),
                ("z.xsl", Tpl("b", "z"))
            )
        );

    [Test]
    public async Task ApplyImports_DoesNotSeeAModuleImportedBySibling()
    {
        // c.xsl ranks above b.xsl, but b.xsl is not imported by c.xsl, so the built-in rule applies.
        var validator = Schema(
            Principal($"<xsl:import href=\"b.xsl\"/><xsl:import href=\"c.xsl\"/>{Run}{Rule("[]")}"),
            ("b.xsl", Tpl("b", "b")),
            ("c.xsl", Tpl("b", "[<xsl:apply-imports/>]"))
        );

        await AssertValid(validator);
    }

    [Test]
    public async Task ApplyImports_ChoosesByPriorityAmongTheImportedRules() =>
        await AssertValid(
            Schema(
                Principal($"<xsl:import href=\"lib.xsl\"/>{Tpl("b", "[<xsl:apply-imports/>]")}{Run}{Rule("[name]")}"),
                ("lib.xsl", Tpl("*", "star") + Tpl("b", "name"))
            )
        );

    [Test]
    public async Task ApplyImports_WithoutAnImportedRule_RunsTheBuiltInRule() =>
        await AssertValid(
            Schema(
                Principal($"<xsl:import href=\"lib.xsl\"/>{Tpl("b", "[<xsl:apply-imports/>]")}{Run}{Rule("[text]")}"),
                ("lib.xsl", Tpl("c", "other"))
            ),
            "<a><b>text</b></a>"
        );

    [Test]
    public async Task ApplyImports_PassesTheWithParamValues() =>
        await AssertValid(
            Schema(
                Principal(
                    $"<xsl:import href=\"lib.xsl\"/>{Tpl("b", "<xsl:apply-imports><xsl:with-param name=\"v\" select=\"'x'\"/></xsl:apply-imports>")}{Run}{Rule("lib-x")}"
                ),
                ("lib.xsl", Tpl("b", "<xsl:param name=\"v\"/>lib-<xsl:value-of select=\"$v\"/>"))
            )
        );

    [Test]
    public async Task ApplyImports_InANamedTemplateCalledFromARule_UsesTheCurrentRule() =>
        await AssertValid(
            Schema(
                Principal(
                    $"<xsl:import href=\"lib.xsl\"/>{Tpl("b", "<xsl:call-template name=\"t\"/>")}<xsl:template name=\"t\"><xsl:apply-imports/></xsl:template>{Run}{Rule("lib")}"
                ),
                ("lib.xsl", Tpl("b", "lib"))
            )
        );

    [Test]
    public async Task ApplyImports_WithoutACurrentTemplateRule_IsTheDynamicErrorXtde0560()
    {
        var validator = Build(
            Principal(
                $"<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:apply-imports/></xsl:function>{Rule("x")}"
            )
        );

        var result = Validate(validator, "<a><b/></a>");

        await Assert.That(result.Issues.Any(issue => issue.Constraint == "XTDE0560")).IsTrue();
    }

    [Test]
    public async Task ApplyImports_WithAnotherChild_IsAStaticError()
    {
        var failure = BuildFailure(
            Principal(
                $"<xsl:template match=\"b\"><xsl:apply-imports><x/></xsl:apply-imports></xsl:template>{Run}{Rule("x")}"
            )
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task ApplyImports_InAForEach_KeepsTheCurrentRuleOfTheEnclosingTemplate() =>
        // Limitation: xsl:for-each does not reset the current template rule, so the imported rule is still found.
        await AssertValid(
            Schema(
                Principal(
                    $"<xsl:import href=\"lib.xsl\"/>{Tpl("b", "<xsl:for-each select=\".\">[<xsl:apply-imports/>]</xsl:for-each>")}{Run}{Rule("[lib]")}"
                ),
                ("lib.xsl", Tpl("b", "lib"))
            )
        );

    [Test]
    public async Task ApplyImports_WithAnAtomicContextItem_IsTheDynamicErrorXtte0510()
    {
        var validator = Schema(
            Principal(
                $"<xsl:import href=\"lib.xsl\"/>{Tpl("b", "<xsl:for-each select=\"1\"><xsl:apply-imports/></xsl:for-each>")}{Run}{Rule("x")}"
            ),
            ("lib.xsl", Tpl("b", "lib"))
        );

        var result = Validate(validator, "<a><b/></a>");

        await Assert.That(result.Issues.Any(issue => issue.Constraint == "XTTE0510")).IsTrue();
    }

    [Test]
    public async Task ApplyImports_WithAFailingWithParamValue_FailsTheRun()
    {
        var validator = Schema(
            Principal(
                $"<xsl:import href=\"lib.xsl\"/>{Tpl("b", "<xsl:apply-imports><xsl:with-param name=\"v\" select=\"1 idiv 0\"/></xsl:apply-imports>")}{Run}{Rule("x")}"
            ),
            ("lib.xsl", Tpl("b", "lib"))
        );

        var result = Validate(validator, "<a><b/></a>");

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task ApplyImports_WithTextContent_IsAStaticError()
    {
        var failure = BuildFailure(
            Principal(
                $"<xsl:template match=\"b\"><xsl:apply-imports>text</xsl:apply-imports></xsl:template>{Run}{Rule("x")}"
            )
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task ApplyImports_WithAnInvalidWithParam_IsAStaticError()
    {
        var failure = BuildFailure(
            Principal(
                $"<xsl:template match=\"b\"><xsl:apply-imports><xsl:with-param select=\"1\"/></xsl:apply-imports></xsl:template>{Run}{Rule("x")}"
            )
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }
}
