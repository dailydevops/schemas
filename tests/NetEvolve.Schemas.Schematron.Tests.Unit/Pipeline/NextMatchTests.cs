namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:next-match</c> (XSLT 2.0 section 6.7, #18): the instruction continues with the next template rule that matches the context
/// node, in the order of import precedence, priority, and declaration order, after the current template rule.
/// </summary>
public class NextMatchTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";
    private const string Next = "<xsl:next-match/>";

    private static string Principal(string body) =>
        Wrap(Ns + body, $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\"");

    private static string Module(string body) => $"<xsl:stylesheet version=\"2.0\" {Xsl}>{body}</xsl:stylesheet>";

    private static string Tpl(string match, string body, string attributes = "") =>
        $"<xsl:template match=\"{match}\"{attributes}>{body}</xsl:template>";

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

    private static Task AssertOutput(string body, string expected, string instruction = "<a><b/></a>") =>
        AssertValid(Build(Principal(body + Run + Rule(expected))), instruction);

    [Test]
    public async Task NextMatch_ContinuesWithTheRuleOfTheNextLowerPriority() =>
        await AssertOutput(
            Tpl("b", "hi[" + Next + "]", " priority=\"2\"") + Tpl("b", "lo", " priority=\"1\""),
            "hi[lo]"
        );

    [Test]
    public async Task NextMatch_UsesTheDefaultPriorityOfThePatterns() =>
        await AssertOutput(Tpl("*", "star") + Tpl("b", "name[" + Next + "]"), "name[star]");

    [Test]
    public async Task NextMatch_AmongEqualPriorities_FollowsTheDeclarationOrderBackwards() =>
        await AssertOutput(
            Tpl("b", "first") + Tpl("b", "second[" + Next + "]") + Tpl("b", "third[" + Next + "]"),
            "third[second[first]]"
        );

    [Test]
    public async Task NextMatch_ChainsThroughAllMatchingRulesThenTheBuiltInRule() =>
        await AssertOutput(
            Tpl("b", "p[" + Next + "]", " priority=\"3\"") + Tpl("b", "q[" + Next + "]", " priority=\"2\""),
            "p[q[text]]",
            "<a><b>text</b></a>"
        );

    [Test]
    public async Task NextMatch_WithoutFurtherRule_RunsTheBuiltInRuleForAnElement() =>
        // The built-in rule of an element applies the templates to the children.
        await AssertOutput(Tpl("b", "[" + Next + "]") + Tpl("c", "c"), "[c]", "<a><b><c/></b></a>");

    [Test]
    public async Task NextMatch_SkipsARuleThatDoesNotMatch() =>
        await AssertOutput(
            Tpl("b", "top[" + Next + "]", " priority=\"3\"")
                + Tpl("c", "other", " priority=\"2\"")
                + Tpl("*", "any", " priority=\"1\""),
            "top[any]"
        );

    [Test]
    public async Task NextMatch_ContinuesWithARuleOfAnImportedModule() =>
        await AssertValid(
            Schema(
                Principal($"<xsl:import href=\"lib.xsl\"/>{Tpl("b", "[" + Next + "]")}{Run}{Rule("[lib]")}"),
                ("lib.xsl", Tpl("b", "lib"))
            )
        );

    [Test]
    public async Task NextMatch_PrefersTheImportPrecedenceOverThePriority() =>
        // The importing module wins at any priority, so the next rule is the imported one, though its priority is higher.
        await AssertValid(
            Schema(
                Principal(
                    $"<xsl:import href=\"lib.xsl\"/>{Tpl("*", "[" + Next + "]", " priority=\"-5\"")}{Run}{Rule("[lib]")}"
                ),
                ("lib.xsl", Tpl("b", "lib", " priority=\"9\""))
            )
        );

    [Test]
    public async Task NextMatch_CrossesTheModulesOfAnImportTree() =>
        await AssertValid(
            Schema(
                Principal($"<xsl:import href=\"a.xsl\"/>{Tpl("b", "p(" + Next + ")")}{Run}{Rule("p(a(z))")}"),
                ("a.xsl", $"<xsl:import href=\"z.xsl\"/>{Tpl("b", "a(" + Next + ")")}"),
                ("z.xsl", Tpl("b", "z"))
            )
        );

    [Test]
    public async Task NextMatch_InAMode_ContinuesWithinThatModeOnly() =>
        await AssertValid(
            Build(
                Principal(
                    Tpl("b", "def")
                        + Tpl("b", "m1[" + Next + "]", " mode=\"m\" priority=\"2\"")
                        + Tpl("b", "m2", " mode=\"m\" priority=\"1\"")
                        + "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/*\" mode=\"m\"/></xsl:function>"
                        + Rule("m1[m2]")
                )
            )
        );

    [Test]
    public async Task NextMatch_InAMode_FallsBackToTheBuiltInRuleOfThatMode() =>
        await AssertValid(
            Build(
                Principal(
                    Tpl("b", "def")
                        + Tpl("b", "m1[" + Next + "]", " mode=\"m\"")
                        + "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/*\" mode=\"m\"/></xsl:function>"
                        + Rule("m1[t]")
                )
            ),
            "<a><b>t</b></a>"
        );

    [Test]
    public async Task NextMatch_AfterAnApplyImports_ContinuesFromTheImportedRule() =>
        await AssertValid(
            Schema(
                Principal(
                    $"<xsl:import href=\"lib.xsl\"/>{Tpl("b", "[<xsl:apply-imports/>]")}{Run}{Rule("[lib(any)]")}"
                ),
                ("lib.xsl", Tpl("b", "lib(" + Next + ")", " priority=\"2\"") + Tpl("*", "any", " priority=\"1\""))
            )
        );

    [Test]
    public async Task NextMatch_PassesTheWithParamValues() =>
        await AssertOutput(
            Tpl("b", "<xsl:next-match><xsl:with-param name=\"v\" select=\"'x'\"/></xsl:next-match>", " priority=\"2\"")
                + Tpl("b", "<xsl:param name=\"v\"/>low-<xsl:value-of select=\"$v\"/>", " priority=\"1\""),
            "low-x"
        );

    [Test]
    public async Task NextMatch_InANamedTemplateCalledFromARule_UsesTheCurrentRule() =>
        await AssertOutput(
            Tpl("b", "<xsl:call-template name=\"t\"/>", " priority=\"2\"")
                + "<xsl:template name=\"t\"><xsl:next-match/></xsl:template>"
                + Tpl("b", "low", " priority=\"1\""),
            "low"
        );

    [Test]
    public async Task NextMatch_InAForEach_KeepsTheCurrentRuleOfTheEnclosingTemplate() =>
        // Limitation: xsl:for-each does not reset the current template rule.
        await AssertOutput(
            Tpl("b", "<xsl:for-each select=\".\">[<xsl:next-match/>]</xsl:for-each>", " priority=\"2\"")
                + Tpl("b", "low", " priority=\"1\""),
            "[low]"
        );

    [Test]
    public async Task NextMatch_WithoutACurrentTemplateRule_IsTheDynamicErrorXtde0560()
    {
        var validator = Build(
            Principal(
                $"<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:next-match/></xsl:function>{Rule("x")}"
            )
        );

        var result = Validate(validator, "<a><b/></a>");

        await Assert.That(result.Issues.Any(issue => issue.Constraint == "XTDE0560")).IsTrue();
    }

    [Test]
    public async Task NextMatch_InTheBuiltInRule_IsTheDynamicErrorXtde0560()
    {
        // A named template called from nowhere in a rule has no current rule; the built-in rule has none either.
        var validator = Build(
            Principal(
                "<xsl:template name=\"t\"><xsl:next-match/></xsl:template>"
                    + "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:call-template name=\"t\"/></xsl:function>"
                    + Rule("x")
            )
        );

        var result = Validate(validator, "<a><b/></a>");

        await Assert.That(result.Issues.Any(issue => issue.Constraint == "XTDE0560")).IsTrue();
    }

    [Test]
    public async Task NextMatch_WithAnAtomicContextItem_IsTheDynamicErrorXtte0510()
    {
        var validator = Build(
            Principal(Tpl("b", "<xsl:for-each select=\"1\"><xsl:next-match/></xsl:for-each>") + Run + Rule("x"))
        );

        var result = Validate(validator, "<a><b/></a>");

        await Assert.That(result.Issues.Any(issue => issue.Constraint == "XTTE0510")).IsTrue();
    }

    [Test]
    public async Task NextMatch_WithAFailingWithParamValue_FailsTheRun()
    {
        var validator = Build(
            Principal(
                Tpl(
                    "b",
                    "<xsl:next-match><xsl:with-param name=\"v\" select=\"1 idiv 0\"/></xsl:next-match>",
                    " priority=\"2\""
                )
                    + Tpl("b", "low", " priority=\"1\"")
                    + Run
                    + Rule("x")
            )
        );

        var result = Validate(validator, "<a><b/></a>");

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task NextMatch_WithAnotherChild_IsAStaticError()
    {
        var failure = BuildFailure(Principal(Tpl("b", "<xsl:next-match><x/></xsl:next-match>") + Run + Rule("x")));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task NextMatch_WithTextContent_IsAStaticError()
    {
        var failure = BuildFailure(Principal(Tpl("b", "<xsl:next-match>text</xsl:next-match>") + Run + Rule("x")));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task NextMatch_WithAnInvalidWithParam_IsAStaticError()
    {
        var failure = BuildFailure(
            Principal(Tpl("b", "<xsl:next-match><xsl:with-param select=\"1\"/></xsl:next-match>") + Run + Rule("x"))
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }
}
